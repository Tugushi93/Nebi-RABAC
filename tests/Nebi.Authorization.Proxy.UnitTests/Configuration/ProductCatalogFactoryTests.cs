using Nebi.Authorization.Configuration;
using Nebi.Authorization.Proxy.Routing;
using Nebi.Authorization.Proxy.UnitTests.TestDoubles;

namespace Nebi.Authorization.Proxy.UnitTests.Configuration;

public class ProductCatalogFactoryTests
{
    [Fact]
    public void Create_builds_the_catalog_from_valid_configuration()
    {
        var catalog = ProductCatalogFactory.Create(Options(
            ("hr", TestData.ProductOptions("hr", "ScopedRbac", true, "/hr")),
            ("crm", TestData.ProductOptions("crm", "StandardRbac", true, "/crm"))));

        Assert.Equal(2, catalog.Products.Count);
        Assert.True(catalog.TryGet("hr", out var hr));
        Assert.Equal(AuthorizationMode.ScopedRbac, hr.AuthorizationMode);
        Assert.True(catalog.TryGet("crm", out var crm));
        Assert.Equal(AuthorizationMode.StandardRbac, crm.AuthorizationMode);
    }

    [Fact]
    public void Create_matches_product_identifiers_case_insensitively()
    {
        var catalog = ProductCatalogFactory.Create(Options(("hr", TestData.ProductOptions())));

        Assert.True(catalog.TryGet("HR", out _));
    }

    [Fact]
    public void Create_rejects_an_empty_catalog()
    {
        var exception = Assert.Throws<ProxyConfigurationException>(
            () => ProductCatalogFactory.Create(new ProductCatalogOptions()));

        Assert.Contains(exception.Errors, error => error.Contains("No products are configured"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Rbac")]
    [InlineData("Standard")]
    public void Create_rejects_an_unsupported_authorization_mode(string? mode)
    {
        var exception = Assert.Throws<ProxyConfigurationException>(
            () => ProductCatalogFactory.Create(Options(("hr", TestData.ProductOptions(mode: mode)))));

        Assert.Contains(exception.Errors, error => error.Contains("AuthorizationMode"));
    }

    [Theory]
    [InlineData("1")]
    [InlineData("2")]
    [InlineData("99")]
    public void Create_rejects_a_numeric_authorization_mode(string mode)
    {
        // A number would bind to an enum without complaint, including values no strategy serves,
        // so the mode has to be spelled out.
        var exception = Assert.Throws<ProxyConfigurationException>(
            () => ProductCatalogFactory.Create(Options(("hr", TestData.ProductOptions(mode: mode)))));

        Assert.Contains(exception.Errors, error => error.Contains("AuthorizationMode"));
    }

    [Fact]
    public void Create_never_falls_back_to_StandardRbac_when_the_mode_is_invalid()
    {
        var exception = Record.Exception(
            () => ProductCatalogFactory.Create(Options(("hr", TestData.ProductOptions(mode: "Nonsense")))));

        Assert.IsType<ProxyConfigurationException>(exception);
    }

    [Fact]
    public void Create_requires_Enabled_to_be_stated()
    {
        var exception = Assert.Throws<ProxyConfigurationException>(
            () => ProductCatalogFactory.Create(Options(("hr", TestData.ProductOptions(enabled: null)))));

        Assert.Contains(exception.Errors, error => error.Contains("Enabled is required"));
    }

    [Fact]
    public void Create_keeps_disabled_products_in_the_catalog()
    {
        var catalog = ProductCatalogFactory.Create(Options(("hr", TestData.ProductOptions(enabled: false))));

        Assert.True(catalog.TryGet("hr", out var product));
        Assert.False(product.Enabled);
    }

    [Fact]
    public void Create_rejects_a_key_that_disagrees_with_the_product_identifier()
    {
        var exception = Assert.Throws<ProxyConfigurationException>(
            () => ProductCatalogFactory.Create(Options(("hr", TestData.ProductOptions(productId: "human-resources")))));

        Assert.Contains(exception.Errors, error => error.Contains("does not match ProductId"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("hr")]
    [InlineData("/")]
    [InlineData("/hr/")]
    [InlineData("/{tenant}")]
    public void Create_rejects_an_invalid_path_prefix(string? pathPrefix)
    {
        var exception = Assert.Throws<ProxyConfigurationException>(
            () => ProductCatalogFactory.Create(Options(("hr", TestData.ProductOptions(pathPrefix: pathPrefix)))));

        Assert.Contains(exception.Errors, error => error.Contains("PathPrefix"));
    }

    [Fact]
    public void Create_rejects_two_products_sharing_a_path_prefix()
    {
        var exception = Assert.Throws<ProxyConfigurationException>(() => ProductCatalogFactory.Create(Options(
            ("hr", TestData.ProductOptions("hr", pathPrefix: "/shared")),
            ("crm", TestData.ProductOptions("crm", "StandardRbac", true, "/shared")))));

        Assert.Contains(exception.Errors, error => error.Contains("is already used by product"));
    }

    [Fact]
    public void Create_rejects_a_path_prefix_nested_inside_another()
    {
        // "/hr/admin" under "/hr" would make product resolution depend on route ordering.
        var exception = Assert.Throws<ProxyConfigurationException>(() => ProductCatalogFactory.Create(Options(
            ("hr", TestData.ProductOptions("hr", pathPrefix: "/hr")),
            ("hradmin", TestData.ProductOptions("hradmin", "StandardRbac", true, "/hr/admin")))));

        Assert.Contains(exception.Errors, error => error.Contains("overlaps with"));
    }

    [Fact]
    public void Create_reports_every_error_at_once()
    {
        var exception = Assert.Throws<ProxyConfigurationException>(() => ProductCatalogFactory.Create(Options(
            ("hr", TestData.ProductOptions("hr", mode: "Nope")),
            ("crm", TestData.ProductOptions("crm", "StandardRbac", null, "/crm")))));

        Assert.Equal(2, exception.Errors.Count);
    }

    private static ProductCatalogOptions Options(params (string Key, ProductOptions Product)[] products)
    {
        var options = new ProductCatalogOptions();
        foreach (var (key, product) in products)
        {
            options.Products[key] = product;
        }

        return options;
    }
}
