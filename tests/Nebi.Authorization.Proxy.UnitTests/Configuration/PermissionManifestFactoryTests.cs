using Nebi.Authorization.Configuration;
using Nebi.Authorization.Proxy.Routing;
using Nebi.Authorization.Proxy.UnitTests.TestDoubles;

namespace Nebi.Authorization.Proxy.UnitTests.Configuration;

public class PermissionManifestFactoryTests
{
    private static readonly ProductCatalog Catalog = new(
    [
        TestData.Product("hr", AuthorizationMode.ScopedRbac),
        TestData.Product("crm", AuthorizationMode.StandardRbac)
    ]);

    [Fact]
    public void Create_builds_the_manifest_from_valid_configuration()
    {
        var manifest = PermissionManifestFactory.Create(
            Options("hr", Endpoint("GET", "/employees/{employeeId}", "hr.employee.read", "Person", "employeeId")),
            Catalog);

        Assert.True(manifest.ContainsProduct("hr"));

        var entry = Assert.Single(manifest.Manifests).Endpoints.Single();
        Assert.Equal("GET", entry.Method);
        Assert.Equal(ScopeRequirement.Person, entry.ScopeRequirement);
        Assert.Equal("employeeId", entry.ResourceTarget!.Key);
        Assert.Equal(ResourceTargetSource.Route, entry.ResourceTarget.Source);
    }

    [Fact]
    public void Create_upper_cases_the_http_method()
    {
        var manifest = PermissionManifestFactory.Create(
            Options("crm", Endpoint("get", "/customers", "crm.customer.list", "None")),
            Catalog);

        Assert.Equal("GET", manifest.Manifests.Single().Endpoints.Single().Method);
    }

    [Fact]
    public void Create_rejects_a_manifest_for_an_unconfigured_product()
    {
        var exception = Assert.Throws<ProxyConfigurationException>(() => PermissionManifestFactory.Create(
            Options("billing", Endpoint("GET", "/invoices", "billing.invoice.list", "None")),
            Catalog));

        Assert.Contains(exception.Errors, error => error.Contains("no product with this identifier", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Create_requires_a_manifest_version()
    {
        var options = Options("hr", Endpoint("GET", "/employees", "hr.employee.list", "None"));
        options.PermissionManifests["hr"].ManifestVersion = null;

        var exception = Assert.Throws<ProxyConfigurationException>(() => PermissionManifestFactory.Create(options, Catalog));

        Assert.Contains(exception.Errors, error => error.Contains("ManifestVersion"));
    }

    [Fact]
    public void Create_rejects_a_manifest_with_no_endpoints()
    {
        var options = Options("hr");

        var exception = Assert.Throws<ProxyConfigurationException>(() => PermissionManifestFactory.Create(options, Catalog));

        Assert.Contains(exception.Errors, error => error.Contains("declares no endpoints"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("FETCH")]
    [InlineData("*")]
    public void Create_rejects_an_unsupported_http_method(string? method)
    {
        var exception = Assert.Throws<ProxyConfigurationException>(() => PermissionManifestFactory.Create(
            Options("hr", Endpoint(method, "/employees", "hr.employee.list", "None")),
            Catalog));

        Assert.Contains(exception.Errors, error => error.Contains("supported HTTP method"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("employees")]
    public void Create_rejects_an_invalid_route_pattern(string? routePattern)
    {
        var exception = Assert.Throws<ProxyConfigurationException>(() => PermissionManifestFactory.Create(
            Options("hr", Endpoint("GET", routePattern, "hr.employee.list", "None")),
            Catalog));

        Assert.Contains(exception.Errors, error => error.Contains("RoutePattern"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("hremployeelist")]
    [InlineData("hr employee list")]
    public void Create_rejects_a_permission_key_that_is_not_a_stable_dotted_identifier(string? key)
    {
        var exception = Assert.Throws<ProxyConfigurationException>(() => PermissionManifestFactory.Create(
            Options("hr", Endpoint("GET", "/employees", key, "None")),
            Catalog));

        Assert.Contains(exception.Errors, error => error.Contains("PermissionKey"));
    }

    [Fact]
    public void Create_rejects_a_duplicate_method_and_route_pattern()
    {
        var exception = Assert.Throws<ProxyConfigurationException>(() => PermissionManifestFactory.Create(
            Options(
                "hr",
                Endpoint("GET", "/employees", "hr.employee.list", "None"),
                Endpoint("GET", "/employees", "hr.employee.search", "None")),
            Catalog));

        Assert.Contains(exception.Errors, error => error.Contains("duplicate declaration"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Everything")]
    public void Create_rejects_an_unsupported_scope_requirement(string? scope)
    {
        var exception = Assert.Throws<ProxyConfigurationException>(() => PermissionManifestFactory.Create(
            Options("hr", Endpoint("GET", "/employees", "hr.employee.list", scope)),
            Catalog));

        Assert.Contains(exception.Errors, error => error.Contains("ScopeRequirement"));
    }

    [Fact]
    public void Create_rejects_a_scope_requirement_on_a_StandardRbac_product()
    {
        var exception = Assert.Throws<ProxyConfigurationException>(() => PermissionManifestFactory.Create(
            Options("crm", Endpoint("GET", "/customers/{customerId}", "crm.customer.read", "Person", "customerId")),
            Catalog));

        Assert.Contains(exception.Errors, error => error.Contains("need ScopedRbac", StringComparison.Ordinal));
    }

    [Fact]
    public void Create_requires_a_resource_target_for_a_scope_bearing_permission()
    {
        var exception = Assert.Throws<ProxyConfigurationException>(() => PermissionManifestFactory.Create(
            Options("hr", Endpoint("GET", "/employees/{employeeId}", "hr.employee.read", "Person")),
            Catalog));

        Assert.Contains(exception.Errors, error => error.Contains("requires a ResourceTarget"));
    }

    [Fact]
    public void Create_rejects_a_resource_target_key_that_the_route_pattern_does_not_declare()
    {
        // The identifier could never be resolved at runtime, so the endpoint would fail every
        // request. Catching it at startup turns a silent per-request failure into a failed deploy.
        var exception = Assert.Throws<ProxyConfigurationException>(() => PermissionManifestFactory.Create(
            Options("hr", Endpoint("GET", "/employees/{employeeId}", "hr.employee.read", "Person", "personId")),
            Catalog));

        Assert.Contains(exception.Errors, error => error.Contains("is not a parameter of route pattern"));
    }

    [Fact]
    public void Create_rejects_a_resource_target_source_other_than_Route()
    {
        var endpoint = Endpoint("POST", "/employees/{employeeId}/approve", "hr.vacation.approve", "Person", "employeeId");
        endpoint.ResourceTarget!.Source = "Body";

        var exception = Assert.Throws<ProxyConfigurationException>(
            () => PermissionManifestFactory.Create(Options("hr", endpoint), Catalog));

        Assert.Contains(exception.Errors, error => error.Contains("route values only"));
    }

    [Fact]
    public void Create_rejects_a_resource_target_on_a_permission_with_no_scope_requirement()
    {
        var endpoint = Endpoint("GET", "/employees/{employeeId}", "hr.employee.read", "None");
        endpoint.ResourceTarget = new ResourceTargetOptions
        {
            ResourceType = "Person",
            Source = "Route",
            Key = "employeeId"
        };

        var exception = Assert.Throws<ProxyConfigurationException>(
            () => PermissionManifestFactory.Create(Options("hr", endpoint), Catalog));

        Assert.Contains(exception.Errors, error => error.Contains("ScopeRequirement is None"));
    }

    [Fact]
    public void Create_rejects_a_key_that_disagrees_with_the_product_identifier()
    {
        var options = Options("hr", Endpoint("GET", "/employees", "hr.employee.list", "None"));
        options.PermissionManifests["hr"].ProductId = "crm";

        var exception = Assert.Throws<ProxyConfigurationException>(() => PermissionManifestFactory.Create(options, Catalog));

        Assert.Contains(exception.Errors, error => error.Contains("does not match ProductId"));
    }

    private static PermissionManifestOptions Options(string productId, params EndpointPermissionOptions[] endpoints)
        => new()
        {
            PermissionManifests =
            {
                [productId] = new ProductManifestOptions
                {
                    ProductId = productId,
                    ManifestVersion = "test-1",
                    Endpoints = [.. endpoints]
                }
            }
        };

    private static EndpointPermissionOptions Endpoint(
        string? method,
        string? routePattern,
        string? permissionKey,
        string? scope,
        string? targetKey = null) => new()
        {
            Method = method,
            RoutePattern = routePattern,
            PermissionKey = permissionKey,
            ScopeRequirement = scope,
            ResourceTarget = targetKey is null
                ? null
                : new ResourceTargetOptions { ResourceType = "Person", Source = "Route", Key = targetKey }
        };
}
