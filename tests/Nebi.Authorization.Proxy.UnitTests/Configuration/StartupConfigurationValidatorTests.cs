using Microsoft.Extensions.Logging.Abstractions;
using Nebi.Authorization.Configuration;
using Nebi.Authorization.Proxy.Routing;
using Nebi.Authorization.Proxy.UnitTests.TestDoubles;
using Yarp.ReverseProxy.Configuration;

namespace Nebi.Authorization.Proxy.UnitTests.Configuration;

/// <summary>
/// The rules that only exist between the three configuration sources.
/// </summary>
public class StartupConfigurationValidatorTests
{
    [Fact]
    public void Validate_accepts_a_consistent_deployment()
    {
        var exception = Record.Exception(() => Validator().Validate());

        Assert.Null(exception);
    }

    [Fact]
    public void Validate_rejects_a_route_that_declares_no_product()
    {
        var validator = Validator(routes: [FakeProxyConfigProvider.Route("hr-route", "/hr/{**rest}", productId: null)]);

        var exception = Assert.Throws<ProxyConfigurationException>(validator.Validate);

        Assert.Contains(exception.Errors, error => error.Contains("Nebi.ProductId"));
    }

    [Fact]
    public void Validate_rejects_a_route_bound_to_an_unconfigured_product()
    {
        var validator = Validator(routes: [FakeProxyConfigProvider.Route("x", "/billing/{**rest}", "billing")]);

        var exception = Assert.Throws<ProxyConfigurationException>(validator.Validate);

        Assert.Contains(exception.Errors, error => error.Contains("not configured in products.json"));
    }

    [Fact]
    public void Validate_rejects_a_route_path_outside_the_product_path_prefix()
    {
        // Permission lookup strips the prefix before matching, so a route mounted elsewhere
        // would never resolve a permission and every request to it would be refused.
        var validator = Validator(routes: [FakeProxyConfigProvider.Route("hr-route", "/human-resources/{**rest}", "hr")]);

        var exception = Assert.Throws<ProxyConfigurationException>(validator.Validate);

        Assert.Contains(exception.Errors, error => error.Contains("does not sit under the PathPrefix"));
    }

    [Fact]
    public void Validate_rejects_a_route_pointing_at_an_unconfigured_cluster()
    {
        var validator = Validator(
            routes: [FakeProxyConfigProvider.Route("hr-route", "/hr/{**rest}", "hr", clusterId: "missing-cluster")]);

        var exception = Assert.Throws<ProxyConfigurationException>(validator.Validate);

        Assert.Contains(exception.Errors, error => error.Contains("which is not configured"));
    }

    [Fact]
    public void Validate_rejects_a_protected_product_with_no_permission_manifest()
    {
        var validator = Validator(manifest: new PermissionManifest([]));

        var exception = Assert.Throws<ProxyConfigurationException>(validator.Validate);

        Assert.Contains(exception.Errors, error => error.Contains("no endpoint permission manifest"));
    }

    [Fact]
    public void Validate_allows_an_approved_public_route_with_no_permission_manifest()
    {
        var validator = Validator(
            routes: [FakeProxyConfigProvider.Route("hr-public", "/hr/public/ping", "hr", isProtected: false)],
            manifest: new PermissionManifest([]),
            forwarding: new ForwardingOptions { ApprovedPublicRoutes = ["hr-public"] });

        Assert.Null(Record.Exception(validator.Validate));
    }

    [Fact]
    public void Validate_rejects_a_public_route_that_was_never_approved()
    {
        // Route metadata alone is too quiet a place to open a hole in the gate.
        var validator = Validator(
            routes: [FakeProxyConfigProvider.Route("hr-public", "/hr/public/ping", "hr", isProtected: false)]);

        var exception = Assert.Throws<ProxyConfigurationException>(validator.Validate);

        Assert.Contains(exception.Errors, error => error.Contains("ApprovedPublicRoutes"));
    }

    [Fact]
    public void Validate_rejects_an_approval_for_a_route_that_is_no_longer_public()
    {
        // Otherwise the approval silently pre-authorises the next route to take the name.
        var validator = Validator(forwarding: new ForwardingOptions { ApprovedPublicRoutes = ["hr-route"] });

        var exception = Assert.Throws<ProxyConfigurationException>(validator.Validate);

        Assert.Contains(exception.Errors, error => error.Contains("Remove the stale approval"));
    }

    [Fact]
    public void Validate_rejects_an_approval_for_a_route_that_does_not_exist()
    {
        var validator = Validator(forwarding: new ForwardingOptions { ApprovedPublicRoutes = ["deleted-route"] });

        var exception = Assert.Throws<ProxyConfigurationException>(validator.Validate);

        Assert.Contains(exception.Errors, error => error.Contains("deleted-route"));
    }

    [Fact]
    public void Validate_rejects_an_enabled_product_with_no_route()
    {
        var validator = Validator(catalog: new ProductCatalog(
        [
            TestData.Product("hr", AuthorizationMode.ScopedRbac),
            TestData.Product("crm", AuthorizationMode.StandardRbac)
        ]));

        var exception = Assert.Throws<ProxyConfigurationException>(validator.Validate);

        Assert.Contains(exception.Errors, error => error.Contains("no reverse proxy route is bound to it"));
    }

    [Fact]
    public void Validate_rejects_a_deployment_with_no_routes()
    {
        var validator = Validator(routes: []);

        var exception = Assert.Throws<ProxyConfigurationException>(validator.Validate);

        Assert.Contains(exception.Errors, error => error.Contains("no routes are configured"));
    }

    [Fact]
    public void Validate_rejects_an_organization_selection_header_that_is_stripped_as_untrusted()
    {
        // Reusing one name for both would make organization selection silently stop working.
        var validator = Validator(
            organization: new OrganizationContextOptions
            {
                HeaderName = "X-Nebi-Organization-Id",
                MembershipClaimTypes = ["org"],
                AllowHeaderSelection = true
            });

        var exception = Assert.Throws<ProxyConfigurationException>(validator.Validate);

        Assert.Contains(exception.Errors, error => error.Contains("UntrustedInboundHeaders"));
    }

    [Fact]
    public void Validate_accepts_the_collision_when_header_selection_is_turned_off()
    {
        var validator = Validator(
            organization: new OrganizationContextOptions
            {
                HeaderName = "X-Nebi-Organization-Id",
                MembershipClaimTypes = ["org"],
                AllowHeaderSelection = false
            });

        Assert.Null(Record.Exception(validator.Validate));
    }

    private static StartupConfigurationValidator Validator(
        ProductCatalog? catalog = null,
        PermissionManifest? manifest = null,
        IReadOnlyList<RouteConfig>? routes = null,
        OrganizationContextOptions? organization = null,
        ForwardingOptions? forwarding = null)
        => new(
            catalog ?? new ProductCatalog([TestData.Product("hr", AuthorizationMode.ScopedRbac)]),
            manifest ?? new PermissionManifest(
            [
                new EndpointPermissionManifest("hr", "test-1", [TestData.Entry("hr.employee.list")])
            ]),
            new FakeProxyConfigProvider(
                routes ?? [FakeProxyConfigProvider.Route("hr-route", "/hr/{**rest}", "hr")],
                [FakeProxyConfigProvider.Cluster()]),
            TestData.Options(organization ?? new OrganizationContextOptions { MembershipClaimTypes = ["org"] }),
            TestData.Options(forwarding ?? new ForwardingOptions()),
            NullLogger<StartupConfigurationValidator>.Instance);
}
