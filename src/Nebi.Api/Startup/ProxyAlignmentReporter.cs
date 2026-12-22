using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.PublicContracts;

namespace Nebi.Api.Startup;

/// <summary>
/// Compares the product catalog with what the Authorization Proxy is configured to route.
/// </summary>
/// <remarks>
/// <para>
/// The two are deliberately separate. Registering a product in the catalog gives it groups, roles
/// and permissions; it does not give it a gateway route. Trusted route metadata and the endpoint
/// permission manifest are proxy deployment configuration, applied separately and reviewed
/// separately, so an administrative API cannot expose a product by accident.
/// </para>
/// <para>
/// The consequence is that the two can drift, and drift is quiet: a product routed by the proxy
/// but absent from the catalog answers every decision with unknown_product, and looks like a
/// permissions problem rather than a configuration one. This says so at startup.
/// </para>
/// </remarks>
internal static class ProxyAlignmentReporter
{
    public static void Report(IServiceProvider services, ILogger logger)
    {
        var reader = services.GetRequiredService<IAccessConfigurationReader>();
        var routing = services.GetRequiredService<IProxyRoutingInspector>();

        var catalog = reader.GetCurrent().Products;
        var routable = routing.RoutableProducts;

        foreach (var productId in routable)
        {
            var product = catalog.FirstOrDefault(candidate =>
                string.Equals(candidate.ProductId, productId, StringComparison.OrdinalIgnoreCase));

            if (product is null)
            {
                logger.LogError(
                    "Product {ProductId} is routed by the proxy but is not in the access catalog. " +
                    "Every decision for it will be denied with unknown_product.",
                    productId);
            }
            else if (product.Status != EntityStatus.Active)
            {
                logger.LogWarning(
                    "Product {ProductId} is routed by the proxy but is disabled in the access catalog. " +
                    "Every decision for it will be denied with product_inactive.",
                    productId);
            }
        }

        foreach (var product in catalog.Where(product => product.Status == EntityStatus.Active))
        {
            if (!routing.IsRoutable(product.ProductId))
            {
                logger.LogInformation(
                    "Product {ProductId} is registered for access management but is not routed by the " +
                    "proxy. It is administrable and not yet reachable, which is the expected state " +
                    "until its routing and permission metadata are configured.",
                    product.ProductId);
            }
        }

        logger.LogInformation(
            "Access configuration loaded at revision {Revision}: {ProductCount} products, {RoutableCount} routed.",
            reader.GetCurrent().Revision,
            catalog.Count,
            routable.Count);
    }
}
