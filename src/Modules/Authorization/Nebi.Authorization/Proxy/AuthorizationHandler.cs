using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.Proxy.Routing;


namespace Nebi.Authorization.Proxy;

/// <summary>
/// The single authorization handler.
/// </summary>
/// <remarks>
/// <para>
/// Both authorization models share one evaluation: User -&gt; Group -&gt; Role -&gt; Permission,
/// in a product and an organization. Some permissions additionally carry a resource scope. That
/// is a property of the permission, not of the product, so it does not justify two code paths:
/// the earlier split produced two classes whose only difference was whether they attached a
/// resource identifier.
/// </para>
/// <para>
/// This handler prepares the context and asks the central Authorization Service. It evaluates no
/// RBAC and no scope itself, and it contains no condition naming any product.
/// </para>
/// </remarks>
public sealed class AuthorizationHandler : IAuthorizationHandler
{
    private readonly IAuthorizationDecisionProvider _decisionProvider;

    public AuthorizationHandler(IAuthorizationDecisionProvider decisionProvider)
    {
        _decisionProvider = decisionProvider;
    }

    public async ValueTask<AuthorizationDecision> AuthorizeAsync(
        AuthorizationRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var preparation = PrepareContext(request);
        if (preparation.Failure is not null)
        {
            return preparation.Failure;
        }

        return await _decisionProvider
            .DecideAsync(preparation.Context!, cancellationToken)
            .ConfigureAwait(false);
    }

    private static ContextPreparation PrepareContext(AuthorizationRequest request)
    {
        var context = request.Context;
        var permission = request.Permission;

        // Step 2: the decision inputs must all be present. Earlier stages establish them, but a
        // handler that trusted that would forward an under-specified request if the pipeline were
        // ever reordered.
        if (ValidateRequiredContext(context) is { } missingContext)
        {
            return ContextPreparation.Failed(missingContext);
        }

        // Step 3: the permission decides whether a scope is evaluated.
        if (permission.ScopeRequirement == ScopeRequirement.None)
        {
            return ContextPreparation.Ready(context with
            {
                PermissionKey = permission.PermissionKey,
                ScopeRequirement = ScopeRequirement.None,
                ResourceType = null,
                ResourceId = null
            });
        }

        // A scope-bearing permission on a product that does not declare scope support is a
        // configuration contradiction. Startup validation rejects it, so reaching it means
        // configuration changed under a running process. Deny rather than drop the scope check,
        // which would grant more than the manifest asked for.
        if (request.ProductAuthorizationMode != AuthorizationMode.ScopedRbac)
        {
            return ContextPreparation.Failed(
                AuthorizationDecision.Deny(context.CorrelationId, ReasonCodes.ScopeRequirementNotSupported));
        }

        var target = permission.ResourceTarget;
        if (target is null)
        {
            return ContextPreparation.Failed(
                AuthorizationDecision.Deny(context.CorrelationId, ReasonCodes.ResourceTargetNotConfigured));
        }

        if (target.Source != ResourceTargetSource.Route)
        {
            return ContextPreparation.Failed(
                AuthorizationDecision.Deny(context.CorrelationId, ReasonCodes.ResourceTargetSourceUnsupported));
        }

        if (!request.RouteValues.TryGetValue(target.Key, out var resourceId) || string.IsNullOrWhiteSpace(resourceId))
        {
            // The scope check cannot be performed, so the operation does not proceed. The request
            // itself is incomplete, which is why this is reported as a bad request rather than as
            // a denial of an otherwise well-formed call.
            return ContextPreparation.Failed(
                AuthorizationDecision.Deny(context.CorrelationId, ReasonCodes.ResourceTargetMissing));
        }

        return ContextPreparation.Ready(context with
        {
            PermissionKey = permission.PermissionKey,
            ScopeRequirement = permission.ScopeRequirement,
            ResourceType = target.ResourceType,
            ResourceId = resourceId.Trim()
        });
    }

    private static AuthorizationDecision? ValidateRequiredContext(AuthorizationContext context)
    {
        if (string.IsNullOrWhiteSpace(context.UserId))
        {
            return AuthorizationDecision.Deny(context.CorrelationId, ReasonCodes.Unauthenticated);
        }

        if (string.IsNullOrWhiteSpace(context.ProductId))
        {
            return AuthorizationDecision.Deny(context.CorrelationId, ReasonCodes.RouteMetadataMissing);
        }

        if (string.IsNullOrWhiteSpace(context.OrganizationId))
        {
            return AuthorizationDecision.Deny(context.CorrelationId, ReasonCodes.OrganizationRequired);
        }

        return null;
    }

    /// <summary>Either a context ready to be decided on, or the decision that ends the request.</summary>
    private readonly record struct ContextPreparation
    {
        private ContextPreparation(AuthorizationContext? context, AuthorizationDecision? failure)
        {
            Context = context;
            Failure = failure;
        }

        public AuthorizationContext? Context { get; }

        public AuthorizationDecision? Failure { get; }

        public static ContextPreparation Ready(AuthorizationContext context) => new(context, null);

        public static ContextPreparation Failed(AuthorizationDecision failure) => new(null, failure);
    }
}
