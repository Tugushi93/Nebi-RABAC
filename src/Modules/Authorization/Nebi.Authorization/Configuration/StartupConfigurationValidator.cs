using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nebi.Authorization.Proxy.Routing;
using Yarp.ReverseProxy.Configuration;

namespace Nebi.Authorization.Configuration;

/// <summary>
/// Cross-checks the three configuration sources that must agree with each other: the product
/// catalog, the reverse proxy routes, and the endpoint permission manifests.
/// </summary>
/// <remarks>
/// Each source is valid on its own after its own factory has run. This validator catches the
/// errors that only exist between them: a route bound to a product that was never configured, a
/// product mounted at a prefix its routes do not use, a protected product with no manifest.
/// It runs once, during startup, and throws so the process never serves traffic with a
/// configuration whose authorization behaviour is undefined.
/// </remarks>
public sealed class StartupConfigurationValidator
{
    private readonly ProductCatalog _catalog;
    private readonly PermissionManifest _manifest;
    private readonly IProxyConfigProvider _proxyConfigProvider;
    private readonly OrganizationContextOptions _organizationOptions;
    private readonly ForwardingOptions _forwardingOptions;
    private readonly ILogger<StartupConfigurationValidator> _logger;

    public StartupConfigurationValidator(
        ProductCatalog catalog,
        PermissionManifest manifest,
        IProxyConfigProvider proxyConfigProvider,
        IOptions<OrganizationContextOptions> organizationOptions,
        IOptions<ForwardingOptions> forwardingOptions,
        ILogger<StartupConfigurationValidator> logger)
    {
        _catalog = catalog;
        _manifest = manifest;
        _proxyConfigProvider = proxyConfigProvider;
        _organizationOptions = organizationOptions.Value;
        _forwardingOptions = forwardingOptions.Value;
        _logger = logger;
    }

    public void Validate()
    {
        var errors = new List<string>();

        ValidateOrganizationSelectionHeader(errors);

        var proxyConfig = _proxyConfigProvider.GetConfig();
        var clusterIds = proxyConfig.Clusters
            .Select(cluster => cluster.ClusterId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var productsWithRoutes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var approvedPublicRoutes = new HashSet<string>(
            _forwardingOptions.ApprovedPublicRoutes,
            StringComparer.OrdinalIgnoreCase);
        var declaredPublicRoutes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (proxyConfig.Routes.Count == 0)
        {
            errors.Add("ReverseProxy: no routes are configured, so no product can be reached.");
        }

        foreach (var route in proxyConfig.Routes)
        {
            var label = "ReverseProxy:Routes:" + route.RouteId;

            if (route.Metadata is null ||
                !route.Metadata.TryGetValue(ProductRouteMetadata.ProductId, out var productId) ||
                string.IsNullOrWhiteSpace(productId))
            {
                errors.Add(
                    $"{label}: route metadata must declare '{ProductRouteMetadata.ProductId}'. " +
                    "The product is taken from trusted server-side route metadata, never from the request.");
                continue;
            }

            if (!_catalog.TryGet(productId, out var product))
            {
                errors.Add($"{label}: bound to product '{productId}', which is not configured in products.json.");
                continue;
            }

            productsWithRoutes.Add(product.ProductId);

            if (!string.IsNullOrEmpty(route.ClusterId) && !clusterIds.Contains(route.ClusterId))
            {
                errors.Add($"{label}: references cluster '{route.ClusterId}', which is not configured.");
            }

            var path = route.Match?.Path;
            if (string.IsNullOrWhiteSpace(path))
            {
                errors.Add($"{label}: Match.Path is required so the route can be mapped to a product path prefix.");
                continue;
            }

            if (!IsUnderPrefix(path, product.PathPrefix))
            {
                errors.Add(
                    $"{label}: Match.Path '{path}' does not sit under the PathPrefix '{product.PathPrefix}' " +
                    $"configured for product '{product.ProductId}'. Permission lookup would never match.");
            }

            if (IsProtected(route.Metadata))
            {
                if (!_manifest.ContainsProduct(product.ProductId))
                {
                    errors.Add(
                        $"{label}: product '{product.ProductId}' has no endpoint permission manifest. " +
                        "A protected route with no permission metadata is never forwarded, so this deployment " +
                        "could not serve any request.");
                }
            }
            else
            {
                declaredPublicRoutes.Add(route.RouteId);

                if (!approvedPublicRoutes.Contains(route.RouteId))
                {
                    errors.Add(
                        $"{label}: declares '{ProductRouteMetadata.Protected}: false' but is not listed in " +
                        "Forwarding:ApprovedPublicRoutes. Anonymous forwarding needs an explicit approval, " +
                        "so that making a business endpoint public cannot happen as a one-word edit.");
                }
            }

            if (!product.Enabled)
            {
                _logger.LogWarning(
                    "Route {RouteId} is bound to disabled product {ProductId}; requests to it will be rejected.",
                    route.RouteId,
                    product.ProductId);
            }
        }

        foreach (var product in _catalog.Products.Where(product => product.Enabled))
        {
            if (!productsWithRoutes.Contains(product.ProductId))
            {
                errors.Add(
                    $"Products:{product.ProductId}: the product is enabled but no reverse proxy route is bound to it.");
            }
        }

        foreach (var approved in approvedPublicRoutes.Where(route => !declaredPublicRoutes.Contains(route)))
        {
            // A standing approval for a route that is no longer public, or no longer exists, is
            // an approval nobody is reading any more. It would silently pre-approve the next
            // route that happens to take the name.
            errors.Add(
                $"Forwarding:ApprovedPublicRoutes lists '{approved}', which is not a route declaring " +
                $"'{ProductRouteMetadata.Protected}: false'. Remove the stale approval.");
        }

        if (errors.Count > 0)
        {
            throw new ProxyConfigurationException(
                "Product, reverse proxy and permission manifest configuration are inconsistent:",
                errors);
        }

        LogStartupSnapshot(proxyConfig);
    }

    /// <summary>
    /// The header a client selects an organization with must not also be stripped as untrusted.
    /// </summary>
    /// <remarks>
    /// These two lists serve opposite purposes and are easy to converge by accident: the inbound
    /// selection header is something a caller is meant to send, while the forwarded identity
    /// headers are things a caller must never be able to send. If the same name appears in both,
    /// selection is silently removed before it can be read, every multi-organization caller is
    /// rejected as ambiguous, and every single-organization caller is quietly resolved to an
    /// organization it never asked for. That is a failure worth catching at startup.
    /// </remarks>
    private void ValidateOrganizationSelectionHeader(List<string> errors)
    {
        if (!_organizationOptions.AllowHeaderSelection || string.IsNullOrWhiteSpace(_organizationOptions.HeaderName))
        {
            return;
        }

        var stripped = _forwardingOptions.UntrustedInboundHeaders
            .Any(header => string.Equals(header, _organizationOptions.HeaderName, StringComparison.OrdinalIgnoreCase));

        if (stripped)
        {
            errors.Add(
                $"OrganizationContext:HeaderName '{_organizationOptions.HeaderName}' is also listed in " +
                "Forwarding:UntrustedInboundHeaders, so it would be stripped before the organization could be " +
                "read. Use a distinct name for the inbound selection header.");
        }
    }

    private void LogStartupSnapshot(IProxyConfig proxyConfig)
    {
        foreach (var product in _catalog.Products)
        {
            _logger.LogInformation(
                "Product {ProductId} ({DisplayName}) mounted at {PathPrefix} with {AuthorizationMode}; enabled: {Enabled}.",
                product.ProductId,
                product.DisplayName,
                product.PathPrefix,
                product.AuthorizationMode,
                product.Enabled);
        }

        foreach (var manifest in _manifest.Manifests)
        {
            _logger.LogInformation(
                "Permission manifest for {ProductId} version {ManifestVersion} declares {EndpointCount} protected endpoints.",
                manifest.ProductId,
                manifest.ManifestVersion,
                manifest.Endpoints.Count);
        }

        _logger.LogInformation(
            "Configuration validated: {ProductCount} products, {RouteCount} routes, {ClusterCount} clusters.",
            _catalog.Products.Count,
            proxyConfig.Routes.Count,
            proxyConfig.Clusters.Count);
    }

    private static bool IsProtected(IReadOnlyDictionary<string, string>? metadata)
    {
        if (metadata is null || !metadata.TryGetValue(ProductRouteMetadata.Protected, out var value))
        {
            return true;
        }

        return !bool.TryParse(value, out var isProtected) || isProtected;
    }

    private static bool IsUnderPrefix(string path, string prefix)
    {
        if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return path.Length == prefix.Length || path[prefix.Length] == '/';
    }
}
