using Microsoft.Extensions.Configuration;
using Nebi.Authorization.Configuration;
using Nebi.Authorization.Proxy.Routing;

namespace Nebi.Authorization.Proxy.UnitTests.Configuration;

/// <summary>
/// Guards the configuration that actually ships. A sample that no longer validates is a broken
/// deliverable, and it is the first thing anyone onboarding a product copies.
/// </summary>
public class SampleConfigurationTests
{
    private static readonly string ConfigurationDirectory = FindConfigurationDirectory();

    [Fact]
    public void The_shipped_products_file_validates()
    {
        var catalog = ProductCatalogFactory.Create(Load<ProductCatalogOptions>("products.json"));

        Assert.True(catalog.TryGet("hr", out var hr));
        Assert.Equal(AuthorizationMode.ScopedRbac, hr.AuthorizationMode);

        Assert.True(catalog.TryGet("crm", out var crm));
        Assert.Equal(AuthorizationMode.StandardRbac, crm.AuthorizationMode);
    }

    [Fact]
    public void The_shipped_permission_manifests_validate_against_the_shipped_products()
    {
        var catalog = ProductCatalogFactory.Create(Load<ProductCatalogOptions>("products.json"));
        var manifest = PermissionManifestFactory.Create(Load<PermissionManifestOptions>("permissions.json"), catalog);

        Assert.True(manifest.ContainsProduct("hr"));
        Assert.True(manifest.ContainsProduct("crm"));
    }

    [Fact]
    public void Every_shipped_permission_key_is_namespaced_by_its_product()
    {
        var catalog = ProductCatalogFactory.Create(Load<ProductCatalogOptions>("products.json"));
        var manifest = PermissionManifestFactory.Create(Load<PermissionManifestOptions>("permissions.json"), catalog);

        foreach (var productManifest in manifest.Manifests)
        {
            foreach (var endpoint in productManifest.Endpoints)
            {
                Assert.StartsWith(productManifest.ProductId + ".", endpoint.PermissionKey, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void Scope_bearing_endpoints_are_declared_only_for_scoped_products()
    {
        var catalog = ProductCatalogFactory.Create(Load<ProductCatalogOptions>("products.json"));
        var manifest = PermissionManifestFactory.Create(Load<PermissionManifestOptions>("permissions.json"), catalog);

        foreach (var productManifest in manifest.Manifests)
        {
            Assert.True(catalog.TryGet(productManifest.ProductId, out var product));

            foreach (var endpoint in productManifest.Endpoints.Where(e => e.ScopeRequirement != ScopeRequirement.None))
            {
                Assert.Equal(AuthorizationMode.ScopedRbac, product.AuthorizationMode);
                Assert.NotNull(endpoint.ResourceTarget);
            }
        }
    }

    private static T Load<T>(string fileName) where T : class, new()
        => new ConfigurationBuilder()
            .SetBasePath(ConfigurationDirectory)
            .AddJsonFile(fileName, optional: false)
            .Build()
            .Get<T>() ?? new T();

    private static string FindConfigurationDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "src", "Nebi.Api");
            if (File.Exists(Path.Combine(candidate, "products.json")))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException(
            "Could not locate src/Nebi.Api from " + AppContext.BaseDirectory + ".");
    }
}
