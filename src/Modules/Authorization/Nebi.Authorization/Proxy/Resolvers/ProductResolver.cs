using Nebi.Authorization.Proxy.Routing;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Common.Extensions;
using Microsoft.AspNetCore.Http;

namespace Nebi.Authorization.Proxy.Resolvers;

/// <inheritdoc />
public sealed class ProductResolver : IProductResolver
{
    private readonly ProductCatalog _catalog;

    public ProductResolver(ProductCatalog catalog)
    {
        _catalog = catalog;
    }

    public ProductResolutionResult Resolve(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var route = context.GetMatchedRouteConfig();
        if (route?.Metadata is null)
        {
            return ProductResolutionResult.Failed(ReasonCodes.RouteMetadataMissing);
        }

        if (!route.Metadata.TryGetValue(ProductRouteMetadata.ProductId, out var productId) ||
            string.IsNullOrWhiteSpace(productId))
        {
            // The route exists but the operator did not bind it to a product. Fail closed.
            return ProductResolutionResult.Failed(ReasonCodes.RouteMetadataMissing);
        }

        if (!_catalog.TryGet(productId, out var product))
        {
            return ProductResolutionResult.Failed(ReasonCodes.ProductUnknown);
        }

        if (!product.Enabled)
        {
            return ProductResolutionResult.Failed(ReasonCodes.ProductDisabled);
        }

        return ProductResolutionResult.Resolved(product, IsProtected(route.Metadata));
    }

    /// <summary>
    /// A route is protected unless it carries an explicit <c>Nebi.Protected = false</c>.
    /// A typo or a missing key therefore protects the route rather than exposing it.
    /// </summary>
    private static bool IsProtected(IReadOnlyDictionary<string, string> metadata)
    {
        if (!metadata.TryGetValue(ProductRouteMetadata.Protected, out var value))
        {
            return true;
        }

        return !bool.TryParse(value, out var isProtected) || isProtected;
    }
}
