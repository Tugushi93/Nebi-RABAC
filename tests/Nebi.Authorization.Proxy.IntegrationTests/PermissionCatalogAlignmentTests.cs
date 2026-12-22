using Nebi.Authorization.Proxy.Routing;
using Microsoft.Extensions.Configuration;
using Nebi.AccessManagement.Infrastructure.Seed;
using Nebi.Authorization.Configuration;

namespace Nebi.Authorization.Proxy.IntegrationTests;

/// <summary>
/// The proxy's permission manifests and the Authorization Service's permission catalog are two
/// separate configurations that have to agree.
/// </summary>
/// <remarks>
/// <para>
/// A key the proxy sends but the catalog does not know is answered <c>unknown_permission</c>,
/// which looks exactly like a correctly refused request. In production the catalog is published
/// at deploy time and a missing key fails the deploy; here the two are edited by hand, so this
/// test stands in for that check.
/// </para>
/// <para>
/// It covers both the configuration that ships and the one the integration tests run against,
/// because an endpoint is only reachable end to end if both agree about its key.
/// </para>
/// </remarks>
public class PermissionCatalogAlignmentTests
{
    [Theory]
    [InlineData("src/Nebi.Api")]
    [InlineData("tests/Nebi.Authorization.Proxy.IntegrationTests/TestConfiguration")]
    public void Every_permission_key_the_proxy_can_send_exists_in_the_catalog(string configurationDirectory)
    {
        var catalogKeys = AccessConfigurationSeed.Create().Permissions
            .Select(permission => permission.PermissionKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var manifestKeys = LoadManifestKeys(configurationDirectory);

        Assert.NotEmpty(manifestKeys);

        var missing = manifestKeys.Where(key => !catalogKeys.Contains(key)).ToArray();

        Assert.True(
            missing.Length == 0,
            $"Permission keys declared in {configurationDirectory}/permissions.json but absent from the " +
            $"Authorization Service catalog: {string.Join(", ", missing)}.");
    }

    [Theory]
    [InlineData("src/Nebi.Api")]
    [InlineData("tests/Nebi.Authorization.Proxy.IntegrationTests/TestConfiguration")]
    public void Every_permission_key_is_owned_by_the_product_that_declares_it(string configurationDirectory)
    {
        var catalog = AccessConfigurationSeed.Create().Permissions
            .ToDictionary(permission => permission.PermissionKey, StringComparer.OrdinalIgnoreCase);

        var options = Load<PermissionManifestOptions>(configurationDirectory, "permissions.json");

        foreach (var (productId, manifest) in options.PermissionManifests)
        {
            foreach (var endpoint in manifest.Endpoints)
            {
                Assert.True(catalog.TryGetValue(endpoint.PermissionKey!, out var permission));
                Assert.Equal(productId, permission!.ProductId, ignoreCase: true);
            }
        }
    }

    [Theory]
    [InlineData("src/Nebi.Api")]
    [InlineData("tests/Nebi.Authorization.Proxy.IntegrationTests/TestConfiguration")]
    public void The_scope_requirement_the_proxy_declares_matches_the_catalog_dimension(string configurationDirectory)
    {
        // If the two disagree, the proxy either withholds a target the engine needs, or sends one
        // the engine will not look at. Both end in a denial nobody configured.
        var catalog = AccessConfigurationSeed.Create().Permissions
            .ToDictionary(permission => permission.PermissionKey, StringComparer.OrdinalIgnoreCase);

        var options = Load<PermissionManifestOptions>(configurationDirectory, "permissions.json");

        foreach (var manifest in options.PermissionManifests.Values)
        {
            foreach (var endpoint in manifest.Endpoints)
            {
                var permission = catalog[endpoint.PermissionKey!];

                Assert.Equal(
                    permission.TargetDimension.ToString(),
                    endpoint.ScopeRequirement,
                    ignoreCase: true);
            }
        }
    }

    private static HashSet<string> LoadManifestKeys(string configurationDirectory)
        => Load<PermissionManifestOptions>(configurationDirectory, "permissions.json")
            .PermissionManifests
            .SelectMany(manifest => manifest.Value.Endpoints)
            .Select(endpoint => endpoint.PermissionKey!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static T Load<T>(string relativeDirectory, string fileName) where T : class, new()
        => new ConfigurationBuilder()
            .SetBasePath(Path.Combine(RepositoryRoot(), relativeDirectory.Replace('/', Path.DirectorySeparatorChar)))
            .AddJsonFile(fileName, optional: false)
            .Build()
            .Get<T>() ?? new T();

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Nebi.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate the solution root from " + AppContext.BaseDirectory + ".");
    }
}
