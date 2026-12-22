using Nebi.Authorization.Features.Decide;


namespace Nebi.Authorization.Proxy;

/// <summary>
/// Turns a resolved request into an authorization decision.
/// </summary>
/// <remarks>
/// <para>
/// There is exactly one implementation. The interface is kept as a seam, not as a strategy
/// point: it lets the authorization middleware be tested without an HTTP stack behind it, and it
/// keeps the middleware from depending on how a decision is obtained.
/// </para>
/// <para>
/// Implementations prepare context and ask the central Authorization Service. They do not
/// evaluate RBAC or scope themselves.
/// </para>
/// </remarks>
public interface IAuthorizationHandler
{
    ValueTask<AuthorizationDecision> AuthorizeAsync(AuthorizationRequest request, CancellationToken cancellationToken);
}
