namespace Nebi.Authorization.Configuration;

/// <summary>
/// The <c>Products</c> section of <c>products.json</c>.
/// </summary>
public sealed class ProductCatalogOptions
{
    /// <summary>
    /// Keyed by product identifier. The key and the <c>ProductId</c> value must agree; startup
    /// validation rejects a mismatch rather than guessing which one was meant.
    /// </summary>
    public Dictionary<string, ProductOptions> Products { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
