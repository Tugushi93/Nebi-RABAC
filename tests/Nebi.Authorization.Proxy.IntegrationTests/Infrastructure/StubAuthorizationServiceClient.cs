using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using System.Collections.Concurrent;

namespace Nebi.Authorization.Proxy.IntegrationTests.Infrastructure;

/// <summary>
/// A controlled stand-in for the central Authorization Service, so the integration tests exercise
/// the proxy pipeline rather than someone else's RBAC engine.
/// </summary>
public sealed class StubAuthorizationServiceClient : IAuthorizationDecisionProvider
{
    private readonly ConcurrentQueue<AuthorizationContext> _contexts = new();

    /// <summary>Decides every request. Defaults to allowing, so a test states only what it changes.</summary>
    public Func<AuthorizationContext, AuthorizationDecision> Decide { get; set; } =
        context => AuthorizationDecision.Allow(context.CorrelationId);

    public IReadOnlyList<AuthorizationContext> Contexts => [.. _contexts];

    public AuthorizationContext? LastContext => _contexts.LastOrDefault();

    public int CallCount => _contexts.Count;

    public void AlwaysDeny(string reasonCode = ReasonCodes.NoGrant)
        => Decide = context => AuthorizationDecision.Deny(context.CorrelationId, reasonCode);

    public void AlwaysUnavailable(string reasonCode = ReasonCodes.AuthorizationServiceUnavailable)
        => Decide = context => AuthorizationDecision.Unavailable(context.CorrelationId, reasonCode);

    public Task<AuthorizationDecision> DecideAsync(AuthorizationContext context, CancellationToken cancellationToken)
    {
        _contexts.Enqueue(context);

        return Task.FromResult(Decide(context));
    }
}
