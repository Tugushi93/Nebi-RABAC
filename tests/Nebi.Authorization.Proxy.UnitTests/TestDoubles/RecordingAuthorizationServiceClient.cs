using Nebi.Authorization.Features.Decide;


namespace Nebi.Authorization.Proxy.UnitTests.TestDoubles;

/// <summary>
/// Stands in for the central Authorization Service. Records the context it was asked about, so a
/// handler test can assert what the proxy would have sent rather than only what it returned.
/// </summary>
public sealed class RecordingAuthorizationServiceClient : IAuthorizationDecisionProvider
{
    private readonly Func<AuthorizationContext, AuthorizationDecision> _decide;

    public RecordingAuthorizationServiceClient(Func<AuthorizationContext, AuthorizationDecision>? decide = null)
        => _decide = decide ?? (context => AuthorizationDecision.Allow(context.CorrelationId));

    public AuthorizationContext? LastContext { get; private set; }

    public int CallCount { get; private set; }

    public Task<AuthorizationDecision> DecideAsync(AuthorizationContext context, CancellationToken cancellationToken)
    {
        LastContext = context;
        CallCount++;

        return Task.FromResult(_decide(context));
    }
}
