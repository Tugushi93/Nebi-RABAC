using Microsoft.Extensions.Primitives;
using Yarp.ReverseProxy.Configuration;

namespace Nebi.Authorization.Proxy.UnitTests.TestDoubles;

/// <summary>Supplies a fixed YARP configuration, so the cross-configuration rules can be tested.</summary>
public sealed class FakeProxyConfigProvider : IProxyConfigProvider
{
    private readonly FakeProxyConfig _config;

    public FakeProxyConfigProvider(IReadOnlyList<RouteConfig> routes, IReadOnlyList<ClusterConfig> clusters)
        => _config = new FakeProxyConfig(routes, clusters);

    public IProxyConfig GetConfig() => _config;

    public static RouteConfig Route(
        string routeId,
        string path,
        string? productId,
        string clusterId = "test-cluster",
        bool? isProtected = null)
    {
        var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (productId is not null)
        {
            metadata["Nebi.ProductId"] = productId;
        }

        if (isProtected is not null)
        {
            metadata["Nebi.Protected"] = isProtected.Value ? "true" : "false";
        }

        return new RouteConfig
        {
            RouteId = routeId,
            ClusterId = clusterId,
            Match = new RouteMatch { Path = path },
            Metadata = metadata
        };
    }

    public static ClusterConfig Cluster(string clusterId = "test-cluster") => new() { ClusterId = clusterId };

    private sealed class FakeProxyConfig : IProxyConfig
    {
        public FakeProxyConfig(IReadOnlyList<RouteConfig> routes, IReadOnlyList<ClusterConfig> clusters)
        {
            Routes = routes;
            Clusters = clusters;
        }

        public IReadOnlyList<RouteConfig> Routes { get; }

        public IReadOnlyList<ClusterConfig> Clusters { get; }

        public IChangeToken ChangeToken { get; } = new CancellationChangeToken(CancellationToken.None);
    }
}
