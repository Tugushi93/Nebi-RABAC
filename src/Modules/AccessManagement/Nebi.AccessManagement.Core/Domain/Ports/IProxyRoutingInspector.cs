namespace Nebi.AccessManagement.Core.Domain.Ports;

/// <summary>
/// Tells whether the Authorization Proxy is configured to route a product.
/// </summary>
/// <remarks>
/// <para>
/// Registering a product in the access catalog does not make it reachable. The proxy decides what
/// it routes from its own deployment configuration: trusted route metadata in reverseproxy.json
/// and an endpoint permission manifest. Those are deliberately not writable from here, because an
/// administrative API that could open a gateway route would be an administrative API that could
/// expose a product.
/// </para>
/// <para>
/// This port exists so the catalog can say which products are actually routable, and so startup
/// can report a product that is configured on one side and not the other.
/// </para>
/// </remarks>
public interface IProxyRoutingInspector
{
    bool IsRoutable(string productId);

    /// <summary>The products the proxy is configured to route.</summary>
    IReadOnlyCollection<string> RoutableProducts { get; }
}
