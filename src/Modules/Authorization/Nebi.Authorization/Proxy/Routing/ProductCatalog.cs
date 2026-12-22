namespace Nebi.Authorization.Proxy.Routing;

/// <summary>
/// The validated, immutable set of configured products. Registered as a singleton and built once
/// at startup from <c>products.json</c>.
/// </summary>
public sealed class ProductCatalog
{
    private readonly IReadOnlyDictionary<string, Product> _products;

    public ProductCatalog(IEnumerable<Product> products)
    {
        ArgumentNullException.ThrowIfNull(products);

        _products = products.ToDictionary(product => product.ProductId, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyCollection<Product> Products => (IReadOnlyCollection<Product>)_products.Values;

    public bool TryGet(string productId, out Product product) => _products.TryGetValue(productId, out product!);
}
