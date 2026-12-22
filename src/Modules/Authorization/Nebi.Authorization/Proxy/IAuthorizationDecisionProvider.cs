using Nebi.Authorization.Features.Decide;


namespace Nebi.Authorization.Proxy;

/// <summary>
/// The one way the proxy obtains an authorization decision.
/// </summary>
/// <remarks>
/// <para>
/// The proxy states what it needs decided and nothing about who decides it. In this deployment
/// the implementation calls the Authorization module directly, in the same process: both are
/// modules of one application, and a loopback HTTP call between them would add a socket, a
/// serialisation round trip and a second failure mode to a method call.
/// </para>
/// <para>
/// This interface is what keeps that a deployment choice rather than a design one. If the
/// Authorization module later becomes its own service, an HTTP implementation replaces the
/// in-process one here and no middleware, handler or test above it changes.
/// </para>
/// <para>
/// Implementations must fail closed. Anything that is not a decision -- an exception, a timeout,
/// an unreadable answer -- becomes <see cref="AuthorizationOutcome.Unavailable"/>, never
/// <see cref="AuthorizationOutcome.Allowed"/>.
/// </para>
/// </remarks>
public interface IAuthorizationDecisionProvider
{
    Task<AuthorizationDecision> DecideAsync(AuthorizationContext context, CancellationToken cancellationToken);
}
