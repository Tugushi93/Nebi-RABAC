using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Microsoft.Extensions.Options;
using Nebi.AccessManagement.MockData.Domain.Ports;

namespace Nebi.AccessManagement.Platform.Infrastructure.Configuration;

/// <summary>
/// Which products the Authorization Proxy is configured to route.
/// </summary>
/// <remarks>
/// Supplied as deployment configuration rather than read from the proxy files, so the Access
/// Control service does not need the proxy working directory and the two can be deployed apart.
/// Startup compares this list with the product catalog and reports any disagreement.
/// </remarks>
public sealed class ProxyAlignmentOptions
{
    public const string SectionName = "ProxyAlignment";

    /// <summary>Product identifiers the proxy has trusted routes and a permission manifest for.</summary>
    public List<string> RoutableProducts { get; set; } = [];
}

internal sealed class ConfiguredProxyRoutingInspector : IProxyRoutingInspector
{
    private readonly HashSet<string> _routable;

    public ConfiguredProxyRoutingInspector(IOptions<ProxyAlignmentOptions> options)
        => _routable = new HashSet<string>(options.Value.RoutableProducts, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<string> RoutableProducts => _routable;

    public bool IsRoutable(string productId) => _routable.Contains(productId);
}
