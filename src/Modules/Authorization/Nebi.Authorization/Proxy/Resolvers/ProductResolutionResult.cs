using Nebi.Authorization.Proxy.Routing;
namespace Nebi.Authorization.Proxy.Resolvers;

/// <summary>
/// The result of resolving the product that owns the matched route.
/// </summary>
public sealed record ProductResolutionResult
{
    private ProductResolutionResult(Product? product, string? reasonCode, bool isProtected)
    {
        Product = product;
        ReasonCode = reasonCode;
        IsProtected = isProtected;
    }

    public Product? Product { get; }

    public string? ReasonCode { get; }

    /// <summary>False only for routes explicitly marked as public in route metadata.</summary>
    public bool IsProtected { get; }

    public bool Succeeded => Product is not null;

    public static ProductResolutionResult Resolved(Product product, bool isProtected) => new(product, null, isProtected);

    public static ProductResolutionResult Failed(string reasonCode) => new(null, reasonCode, true);
}
