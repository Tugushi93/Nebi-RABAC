using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.Proxy.Routing;


namespace Nebi.Authorization.Proxy.Middleware;

/// <summary>
/// The record of what the proxy established about the current request, kept as an
/// <c>HttpContext</c> feature for the consumers that run after the gate.
/// </summary>
/// <remarks>
/// <para>
/// This is no longer a mutable hand-off between pipeline stages. Resolving the authorization
/// context happens in local variables inside <see cref="ProxyAuthorizationMiddleware"/>, so the
/// order of those steps is expressed by the code that performs them rather than by the order
/// middleware happens to be registered in. What remains here is only the state that outlives the
/// gate and is read by someone else:
/// </para>
/// <list type="bullet">
/// <item><b>CorrelationId</b> — the error contract, the decision log and the forwarded request.</item>
/// <item><b>Product</b> — the request metrics tag and two forwarded headers.</item>
/// <item><b>UserId, OrganizationId, Permission</b> — the forwarded identity headers.</item>
/// <item><b>Decision</b> — the outcome, kept for diagnostics on the request that produced it.</item>
/// </list>
/// <para>
/// Every field but the correlation identifier is write-once, through a method that names the
/// stage that may write it. The authorization fields are recorded only once a decision has
/// allowed the request, so a forwarded request cannot carry identity headers that no Allow
/// produced.
/// </para>
/// </remarks>
public sealed class ProxyRequestContext
{
    public string CorrelationId { get; set; } = string.Empty;

    /// <summary>The product the matched route is bound to, once the route metadata resolved.</summary>
    public Product? Product { get; private set; }

    /// <summary>The authenticated subject, set only after an Allow.</summary>
    public string? UserId { get; private set; }

    /// <summary>The organization the request was authorized in, set only after an Allow.</summary>
    public string? OrganizationId { get; private set; }

    /// <summary>The permission the decision was made against, set only after an Allow.</summary>
    public PermissionMatch? Permission { get; private set; }

    /// <summary>The decision, allow or deny, once one was reached.</summary>
    public AuthorizationDecision? Decision { get; private set; }

    /// <summary>
    /// Records the product. Done as soon as the route metadata resolves, because the request
    /// metrics and the public-route path both need it before any decision exists.
    /// </summary>
    public void SetProduct(Product product) => Product = product;

    /// <summary>Records the decision, whatever it was.</summary>
    public void SetDecision(AuthorizationDecision decision) => Decision = decision;

    /// <summary>
    /// Records the context an Allow was granted for, which is what the forwarding transform
    /// turns into headers on the request to the product.
    /// </summary>
    public void SetAuthorizedContext(string userId, string organizationId, PermissionMatch permission)
    {
        UserId = userId;
        OrganizationId = organizationId;
        Permission = permission;
    }
}
