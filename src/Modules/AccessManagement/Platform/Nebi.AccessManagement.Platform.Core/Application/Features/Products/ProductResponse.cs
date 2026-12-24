namespace Nebi.AccessManagement.Platform.Core.Application.Features.Products;

/// <param name="AuthorizationMode">
/// StandardRbac or ScopedRbac. It declares what the product supports; the proxy reads the same
/// value from its own products.json and the two must agree.
/// </param>
/// <param name="Routable">
/// Whether the proxy is configured to route this product. Registering a product here does not
/// make it reachable: trusted route metadata and a permission manifest are deployment
/// configuration and are applied separately.
/// </param>
public sealed record ProductResponse(
    string ProductId,
    string Name,
    string AuthorizationMode,
    string Status,
    bool Routable);
