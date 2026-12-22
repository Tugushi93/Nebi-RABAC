using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Proxy.Routing;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.Proxy;

namespace Nebi.Api.Gateway;

/// <summary>
/// Connects the proxy module to the Authorization module, in process.
/// </summary>
/// <remarks>
/// <para>
/// This is the composition root's answer to the proxy's question "who decides this". Both are
/// modules of one application, so the answer is a method call: no socket, no serialisation, no
/// second timeout to tune, and no loopback hop that could fail while the process it points at is
/// perfectly healthy.
/// </para>
/// <para>
/// It lives here rather than in either module, which is what keeps the two from referencing each
/// other. The proxy depends on <see cref="IAuthorizationDecisionProvider"/>; the Authorization
/// module exposes <see cref="IAuthorizationDecisionService"/>; the host is the only thing that
/// knows both. Splitting Authorization into its own service later means replacing this class with
/// an HTTP implementation and changing nothing above it.
/// </para>
/// <para>
/// Fail closed is preserved. The engine itself returns denials as decisions, so the only thing
/// left to guard is an unexpected failure, which becomes Unavailable and therefore 503 rather
/// than an allow.
/// </para>
/// </remarks>
internal sealed class InProcessAuthorizationDecisionProvider : IAuthorizationDecisionProvider
{
    private readonly IAuthorizationDecisionService _decisions;
    private readonly ILogger<InProcessAuthorizationDecisionProvider> _logger;

    public InProcessAuthorizationDecisionProvider(
        IAuthorizationDecisionService decisions,
        ILogger<InProcessAuthorizationDecisionProvider> logger)
    {
        _decisions = decisions;
        _logger = logger;
    }

    public Task<AuthorizationDecision> DecideAsync(
        AuthorizationContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var result = _decisions.Decide(new AuthorizationDecisionInput
            {
                UserId = context.UserId,
                OrganizationId = context.OrganizationId,
                ProductId = context.ProductId,
                PermissionKey = context.PermissionKey,
                TargetType = context.ScopeRequirement == ScopeRequirement.None
                    ? null
                    : context.ScopeRequirement.ToString(),
                TargetId = context.ResourceId
            });

            return Task.FromResult(result.Allowed
                ? AuthorizationDecision.Allow(context.CorrelationId, result.Reason)
                : AuthorizationDecision.Deny(context.CorrelationId, result.Reason));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // An engine fault is not a verdict. The message is logged for operators and never
            // returned: it can name entities the caller has no business knowing about.
            _logger.LogError(
                exception,
                "The authorization engine failed while deciding {PermissionKey} for product {ProductId}. " +
                "CorrelationId: {CorrelationId}.",
                context.PermissionKey,
                context.ProductId,
                context.CorrelationId);

            return Task.FromResult(AuthorizationDecision.Unavailable(
                context.CorrelationId,
                ReasonCodes.AuthorizationServiceUnavailable));
        }
    }
}
