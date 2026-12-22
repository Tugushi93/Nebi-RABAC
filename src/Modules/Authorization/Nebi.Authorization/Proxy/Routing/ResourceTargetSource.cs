namespace Nebi.Authorization.Proxy.Routing;

/// <summary>
/// Where a resource identifier is read from. Phase 1 supports route values only.
/// </summary>
/// <remarks>
/// Request-body and query-string sources are deliberately absent: parsing a product's request
/// body inside the proxy would couple the proxy to every product's payload schema, buffer
/// request bodies, and create a second place where the meaning of a request is interpreted.
/// Endpoints whose target only exists in the body must either expose it in the route or be
/// authorized inside the product with an authorization-aware scope contract.
/// </remarks>
public enum ResourceTargetSource
{
    /// <summary>Unset. Treated as invalid configuration and rejected at startup.</summary>
    Unspecified = 0,

    /// <summary>A route value captured by the manifest entry's route pattern.</summary>
    Route = 1
}
