using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Common.Extensions;
using Nebi.Authorization.Common.Identity;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.Proxy.Resolvers;
using Nebi.Authorization.Proxy.Routing;

namespace Nebi.Authorization.Proxy.Middleware;

/// <summary>
/// The gate. One middleware owns the whole authorization use case, from route metadata to the
/// decision that lets a request reach a product.
/// </summary>
/// <remarks>
/// <para>
/// This used to be five middleware components: four that each resolved one part of the context
/// into a shared mutable object, and this one, which then re-checked everything they had written
/// because it could not know whether they had run. The security of that arrangement rested on the
/// registration order of five classes in a different file, and the re-checks existed precisely
/// because that is not something the compiler can enforce.
/// </para>
/// <para>
/// Here the order is a sequence of statements. A step that fails returns; nothing later can run
/// on context that was never established, so there is nothing to re-validate and no way to
/// reorder the steps by editing a pipeline. The resolvers are untouched — each still owns its own
/// rule, and this type calls them in order without knowing how any of them decides anything.
/// </para>
/// <para>
/// The forwarder sits after this middleware in the proxy pipeline, so not calling the next
/// delegate is, by construction, a refusal to forward. There is no second path to a product.
/// </para>
/// </remarks>
public sealed class ProxyAuthorizationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IProductResolver _productResolver;
    private readonly IUserIdentityResolver _userIdentityResolver;
    private readonly IOrganizationContextResolver _organizationContextResolver;
    private readonly IPermissionResolver _permissionResolver;
    private readonly ILogger<ProxyAuthorizationMiddleware> _logger;

    /// <remarks>
    /// Every dependency taken here is a singleton. Conventional middleware is constructed once
    /// from the root provider, so anything scoped has to arrive with the request instead; see
    /// <see cref="InvokeAsync"/>.
    /// </remarks>
    public ProxyAuthorizationMiddleware(
        RequestDelegate next,
        IProductResolver productResolver,
        IUserIdentityResolver userIdentityResolver,
        IOrganizationContextResolver organizationContextResolver,
        IPermissionResolver permissionResolver,
        ILogger<ProxyAuthorizationMiddleware> logger)
    {
        _next = next;
        _productResolver = productResolver;
        _userIdentityResolver = userIdentityResolver;
        _organizationContextResolver = organizationContextResolver;
        _permissionResolver = permissionResolver;
        _logger = logger;
    }

    /// <param name="authorizationHandler">
    /// Resolved per request. It is scoped, because it reaches the authorization engine and the
    /// engine's per-request read of the access configuration; taking it in the constructor would
    /// capture a scoped service in a singleton.
    /// </param>
    public async Task InvokeAsync(HttpContext context, IAuthorizationHandler authorizationHandler)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(authorizationHandler);

        var requestContext = context.GetProxyRequestContext();
        var correlationId = requestContext.CorrelationId;
        var timestamp = Stopwatch.GetTimestamp();

        // 1 and 2. The product comes from the metadata of the server-side route that matched,
        // which is deployment configuration. A request cannot name its own product, so it cannot
        // choose the rules it is judged by. Unknown, disabled, or metadata that does not resolve
        // at all ends the request here.
        var productResolution = _productResolver.Resolve(context);

        if (!productResolution.Succeeded)
        {
            _logger.LogWarning(
                "Product could not be resolved for {Method} {Path}: {ReasonCode}. CorrelationId: {CorrelationId}.",
                context.Request.Method,
                context.Request.Path,
                productResolution.ReasonCode,
                correlationId);

            await RejectAsync(context, requestContext, productResolution.ReasonCode!)
                .ConfigureAwait(false);
            return;
        }

        var product = productResolution.Product!;
        requestContext.SetProduct(product);

        // 3 and 4. A route is public only when its metadata says so explicitly; a missing or
        // malformed key leaves it protected. Which routes may say so is settled at startup, where
        // the configuration validator refuses to start unless the route is also named in
        // Forwarding:ApprovedPublicRoutes. A route reaching this branch has already been approved
        // twice, in two files, by someone who meant it.
        if (!productResolution.IsProtected)
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        // 5. UseAuthentication establishes a principal; it does not require one. Enforcement is
        // here, after the product is known, so a public route can be anonymous and nothing else.
        if (context.User.Identity?.IsAuthenticated != true)
        {
            _logger.LogInformation(
                "Rejected unauthenticated request to product {ProductId}. CorrelationId: {CorrelationId}.",
                product.ProductId,
                correlationId);

            await RejectAsync(context, requestContext, ReasonCodes.Unauthenticated)
                .ConfigureAwait(false);
            return;
        }

        // 6. The token validated but may still carry no claim usable as a subject. Treating that
        // as anonymous would be wrong, and inventing an identifier would be worse.
        if (!_userIdentityResolver.TryResolveUserId(context.User, out var userId))
        {
            _logger.LogWarning(
                "Authenticated principal carries no usable user identifier claim. CorrelationId: {CorrelationId}.",
                correlationId);

            await RejectAsync(context, requestContext, ReasonCodes.UserIdentifierMissing)
                .ConfigureAwait(false);
            return;
        }

        // 7. Both authorization models need exactly one organization. A request that cannot be
        // placed in one does not proceed: the alternative is guessing which one the caller meant.
        var organizationResolution = _organizationContextResolver.Resolve(context, context.User);

        if (!organizationResolution.Succeeded)
        {
            // The identifier itself is not logged: on this path it is unvalidated caller input.
            _logger.LogInformation(
                "Organization context could not be established for product {ProductId}: {ReasonCode}. " +
                "CorrelationId: {CorrelationId}.",
                product.ProductId,
                organizationResolution.ReasonCode,
                correlationId);

            await RejectAsync(context, requestContext, organizationResolution.ReasonCode!)
                .ConfigureAwait(false);
            return;
        }

        var organizationId = organizationResolution.OrganizationId!;

        // 8. Matching is explicit on method and route pattern, with no catch-all. A protected
        // route the manifest does not describe is refused rather than forwarded: forwarding it
        // would be the proxy deciding an endpoint needs no permission, which is a decision only
        // the product owning that endpoint can make.
        var permissionResolution = _permissionResolver.Resolve(product, context);

        if (!permissionResolution.Succeeded)
        {
            _logger.LogWarning(
                "No permission metadata for {Method} {Path} of product {ProductId}: {ReasonCode}. " +
                "CorrelationId: {CorrelationId}.",
                context.Request.Method,
                context.Request.Path,
                product.ProductId,
                permissionResolution.ReasonCode,
                correlationId);

            await RejectAsync(context, requestContext, permissionResolution.ReasonCode!)
                .ConfigureAwait(false);
            return;
        }

        var permission = permissionResolution.Match!;

        // 9. Everything the decision needs is now resolved, so the immutable context can be built
        // once rather than assembled across stages.
        var authorizationContext = new AuthorizationContext
        {
            UserId = userId,
            ProductId = product.ProductId,
            OrganizationId = organizationId,
            PermissionKey = permission.Entry.PermissionKey,
            ScopeRequirement = permission.Entry.ScopeRequirement,
            CorrelationId = correlationId
        };

        // 10. The one handler. No strategy selection: the product's authorization mode is data it
        // is given, not a choice of which implementation runs.
        var decision = await authorizationHandler
            .AuthorizeAsync(
                new AuthorizationRequest
                {
                    Context = authorizationContext,
                    Permission = permission.Entry,
                    ProductAuthorizationMode = product.AuthorizationMode,
                    RouteValues = permission.RouteValues
                },
                context.RequestAborted)
            .ConfigureAwait(false);

        requestContext.SetDecision(decision);
        var elapsed = Stopwatch.GetElapsedTime(timestamp);

        Log(product.ProductId, product.AuthorizationMode, authorizationContext, decision, elapsed);

        // 12. Only an explicit Allow continues. Denied and Unavailable both stop here, so a
        // decision that could not be reached is never mistaken for one that said yes.
        if (!decision.IsAllowed)
        {
            await ProblemResponseWriter.WriteAsync(context, decision.ReasonCode).ConfigureAwait(false);
            return;
        }

        requestContext.SetAuthorizedContext(userId, organizationId, permission);

        await _next(context).ConfigureAwait(false);
    }

    /// <summary>
    /// Refuses the request, recording the refusal on the request context so the forwarding
    /// transform and any later reader see the decision that ended it.
    /// </summary>
    private static async Task RejectAsync(
        HttpContext context,
        ProxyRequestContext requestContext,
        string reasonCode)
    {
        requestContext.SetDecision(AuthorizationDecision.Deny(requestContext.CorrelationId, reasonCode));

        await ProblemResponseWriter.WriteAsync(context, reasonCode).ConfigureAwait(false);
    }

    /// <summary>
    /// Structured decision log. It carries the product, the permission key, the mode, the outcome,
    /// the reason and the duration. It deliberately carries no token, no credential, no request
    /// body and no claim values.
    /// </summary>
    private void Log(
        string productId,
        AuthorizationMode mode,
        AuthorizationContext authorizationContext,
        AuthorizationDecision decision,
        TimeSpan elapsed)
    {
        var level = decision.Outcome switch
        {
            AuthorizationOutcome.Allowed => LogLevel.Information,
            AuthorizationOutcome.Denied => LogLevel.Information,
            _ => LogLevel.Error
        };

        _logger.Log(
            level,
            "Authorization {Decision} for product {ProductId} permission {PermissionKey} using {AuthorizationMode}. " +
            "Reason: {ReasonCode}. Scope: {ScopeRequirement}. Duration: {DurationMs} ms. CorrelationId: {CorrelationId}.",
            decision.Outcome,
            productId,
            authorizationContext.PermissionKey,
            mode,
            decision.ReasonCode,
            authorizationContext.ScopeRequirement,
            elapsed.TotalMilliseconds,
            decision.CorrelationId);
    }
}
