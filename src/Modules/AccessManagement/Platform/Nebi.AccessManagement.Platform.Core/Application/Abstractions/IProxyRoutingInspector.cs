namespace Nebi.AccessManagement.Platform.Core.Application.Abstractions;

/// <summary>
/// Tells whether a product has a gateway in front of it.
/// </summary>
/// <remarks>
/// <para>
/// Registering a product in the access catalog does not make it reachable. Nebi routes nothing:
/// each product runs its own gateway, and whether one exists is deployment configuration that is
/// deliberately not writable from here. An administrative API that could open a gateway route
/// would be an administrative API that could expose a product.
/// </para>
/// <para>
/// This port exists only so the catalog can report <c>ProductResponse.Routable</c>, which is part
/// of the Access Management contract. Nothing in the decision path consults it.
/// </para>
/// </remarks>
public interface IProxyRoutingInspector
{
    bool IsRoutable(string productId);

    /// <summary>The products a gateway is configured for.</summary>
    IReadOnlyCollection<string> RoutableProducts { get; }
}
