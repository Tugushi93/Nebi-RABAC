namespace Nebi.Authorization.Proxy.Routing;

/// <summary>
/// Keys of the YARP route metadata the proxy trusts.
/// </summary>
/// <remarks>
/// The product a request belongs to is taken from the metadata of the server-side route that
/// matched, which is deployment configuration the operator controls. A client-supplied product
/// identifier is never used to choose a route or an authorization strategy.
/// </remarks>
public static class ProductRouteMetadata
{
    /// <summary>Binds a YARP route to a product declared in <c>products.json</c>.</summary>
    public const string ProductId = "Nebi.ProductId";

    /// <summary>
    /// Set to <c>false</c> to mark a route as public (health probes, anonymous endpoints).
    /// Absent or any other value means protected, so forgetting the key fails closed.
    /// </summary>
    public const string Protected = "Nebi.Protected";
}
