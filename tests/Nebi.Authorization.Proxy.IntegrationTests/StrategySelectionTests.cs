using System.Net;
using System.Text;
using Nebi.Authorization.Proxy.IntegrationTests.Infrastructure;
using Nebi.Authorization.Proxy.Routing;

namespace Nebi.Authorization.Proxy.IntegrationTests;

/// <summary>
/// That each product is evaluated under the strategy it is configured with, and that the
/// strategy shows up in what the Authorization Service is asked.
/// </summary>
public class StrategySelectionTests : IAsyncLifetime
{
    private readonly ProxyTestFixture _fixture = new();

    public Task InitializeAsync() => _fixture.InitializeAsync();

    public Task DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task A_ScopedRbac_product_sends_the_resource_the_request_acts_on()
    {
        var response = await _fixture.Client.SendAsync(ProxyTestFixture.Request(
            HttpMethod.Put,
            "/hr/employees/4711",
            content: new StringContent("{}", Encoding.UTF8, "application/json")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var context = _fixture.Authorization.LastContext!;
        Assert.Equal("hr", context.ProductId);
        Assert.Equal("hr.employee.update", context.PermissionKey);
        Assert.Equal(ScopeRequirement.Person, context.ScopeRequirement);
        Assert.Equal("Person", context.ResourceType);
        Assert.Equal("4711", context.ResourceId);
    }

    [Fact]
    public async Task A_StandardRbac_product_sends_no_resource()
    {
        var response = await _fixture.Client.SendAsync(ProxyTestFixture.Request(HttpMethod.Get, "/crm/customers"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var context = _fixture.Authorization.LastContext!;
        Assert.Equal("crm", context.ProductId);
        Assert.Equal("crm.customer.list", context.PermissionKey);
        Assert.Equal(ScopeRequirement.None, context.ScopeRequirement);
        Assert.Null(context.ResourceType);
        Assert.Null(context.ResourceId);
    }

    [Fact]
    public async Task A_ScopedRbac_product_still_has_permissions_with_no_scope()
    {
        await _fixture.Client.SendAsync(ProxyTestFixture.Request(HttpMethod.Get, "/hr/employees"));

        var context = _fixture.Authorization.LastContext!;
        Assert.Equal("hr.employee.list", context.PermissionKey);
        Assert.Equal(ScopeRequirement.None, context.ScopeRequirement);
        Assert.Null(context.ResourceId);
    }

    [Fact]
    public async Task The_resource_identifier_comes_from_the_route_not_the_body()
    {
        // The body names a different employee. Only the route value is used, because the proxy
        // does not parse product payloads.
        await _fixture.Client.SendAsync(ProxyTestFixture.Request(
            HttpMethod.Put,
            "/hr/employees/4711",
            content: new StringContent("""{"employeeId":"9999"}""", Encoding.UTF8, "application/json")));

        Assert.Equal("4711", _fixture.Authorization.LastContext!.ResourceId);
    }

    [Fact]
    public async Task Two_products_on_one_proxy_are_evaluated_independently()
    {
        await _fixture.Client.SendAsync(ProxyTestFixture.Request(HttpMethod.Get, "/hr/employees"));
        await _fixture.Client.SendAsync(ProxyTestFixture.Request(HttpMethod.Get, "/crm/customers"));

        var contexts = _fixture.Authorization.Contexts;
        Assert.Equal(2, contexts.Count);
        Assert.Equal("hr", contexts[0].ProductId);
        Assert.Equal("crm", contexts[1].ProductId);
    }

    [Fact]
    public async Task The_authenticated_subject_and_organization_reach_the_decision()
    {
        await _fixture.Client.SendAsync(ProxyTestFixture.Request(
            HttpMethod.Get,
            "/crm/customers",
            user: "nino",
            organizations: "upgaming,other-org",
            selectedOrganization: "upgaming"));

        var context = _fixture.Authorization.LastContext!;
        Assert.Equal("nino", context.UserId);
        Assert.Equal("upgaming", context.OrganizationId);
    }
}
