using System.Net;
using System.Text.Json;
using System.Text;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Proxy.IntegrationTests.Infrastructure;

namespace Nebi.Authorization.Proxy.IntegrationTests;

/// <summary>
/// What stops a request, and the proof that a stopped request never reached the product.
/// </summary>
public class AuthorizationGateTests : IAsyncLifetime
{
    private readonly ProxyTestFixture _fixture = new();

    public Task InitializeAsync() => _fixture.InitializeAsync();

    public Task DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task An_unauthenticated_request_is_rejected()
    {
        var response = await _fixture.Client.SendAsync(
            ProxyTestFixture.Request(HttpMethod.Get, "/hr/employees", user: null, organizations: null, selectedOrganization: null));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(ReasonCodes.Unauthenticated, await ReasonCode(response));
        Assert.False(_fixture.Upstream.WasCalled);
        Assert.Equal(0, _fixture.Authorization.CallCount);
    }

    [Fact]
    public async Task A_denied_request_never_reaches_the_product()
    {
        _fixture.Authorization.AlwaysDeny(ReasonCodes.NoGrant);

        var response = await _fixture.Client.SendAsync(
            ProxyTestFixture.Request(HttpMethod.Get, "/hr/employees"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ReasonCodes.NoGrant, await ReasonCode(response));
        Assert.False(_fixture.Upstream.WasCalled);
    }

    [Fact]
    public async Task A_denied_write_never_reaches_the_product()
    {
        // The same assertion for a request with a body: a refused write must not be applied.
        _fixture.Authorization.AlwaysDeny(ReasonCodes.TargetOutsideScope);

        var response = await _fixture.Client.SendAsync(ProxyTestFixture.Request(
            HttpMethod.Put,
            "/hr/employees/4711",
            content: new StringContent("""{"name":"changed"}""", Encoding.UTF8, "application/json")));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.False(_fixture.Upstream.WasCalled);
    }

    [Fact]
    public async Task An_unavailable_authorization_service_fails_closed()
    {
        _fixture.Authorization.AlwaysUnavailable();

        var response = await _fixture.Client.SendAsync(
            ProxyTestFixture.Request(HttpMethod.Get, "/hr/employees"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(ReasonCodes.AuthorizationServiceUnavailable, await ReasonCode(response));
        Assert.False(_fixture.Upstream.WasCalled);
    }

    [Fact]
    public async Task A_disabled_product_is_never_forwarded()
    {
        var response = await _fixture.Client.SendAsync(
            ProxyTestFixture.Request(HttpMethod.Get, "/legacy/reports"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ReasonCodes.ProductDisabled, await ReasonCode(response));
        Assert.False(_fixture.Upstream.WasCalled);
        Assert.Equal(0, _fixture.Authorization.CallCount);
    }

    [Fact]
    public async Task A_route_with_no_permission_metadata_is_never_forwarded()
    {
        // The route matches "/hr/{**remainder}", but no manifest entry describes this path.
        var response = await _fixture.Client.SendAsync(
            ProxyTestFixture.Request(HttpMethod.Get, "/hr/payroll/secrets"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ReasonCodes.PermissionMetadataMissing, await ReasonCode(response));
        Assert.False(_fixture.Upstream.WasCalled);
        Assert.Equal(0, _fixture.Authorization.CallCount);
    }

    [Fact]
    public async Task A_method_the_manifest_does_not_declare_is_never_forwarded()
    {
        var response = await _fixture.Client.SendAsync(
            ProxyTestFixture.Request(HttpMethod.Delete, "/hr/employees/4711"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ReasonCodes.PermissionMetadataMissing, await ReasonCode(response));
        Assert.False(_fixture.Upstream.WasCalled);
    }

    [Fact]
    public async Task A_scoped_endpoint_without_its_resource_identifier_is_rejected()
    {
        // "/reports/{employeeId?}" matches with no identifier, so the scope check cannot run.
        var response = await _fixture.Client.SendAsync(
            ProxyTestFixture.Request(HttpMethod.Get, "/hr/reports"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ReasonCodes.ResourceTargetMissing, await ReasonCode(response));
        Assert.False(_fixture.Upstream.WasCalled);
        Assert.Equal(0, _fixture.Authorization.CallCount);
    }

    [Fact]
    public async Task The_same_scoped_endpoint_proceeds_once_the_identifier_is_present()
    {
        var response = await _fixture.Client.SendAsync(
            ProxyTestFixture.Request(HttpMethod.Get, "/hr/reports/4711"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("4711", _fixture.Authorization.LastContext!.ResourceId);
    }

    [Fact]
    public async Task A_request_with_no_organization_is_rejected()
    {
        var response = await _fixture.Client.SendAsync(ProxyTestFixture.Request(
            HttpMethod.Get,
            "/hr/employees",
            organizations: null,
            selectedOrganization: null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ReasonCodes.OrganizationRequired, await ReasonCode(response));
        Assert.False(_fixture.Upstream.WasCalled);
    }

    [Fact]
    public async Task An_organization_the_token_does_not_vouch_for_is_rejected()
    {
        var response = await _fixture.Client.SendAsync(ProxyTestFixture.Request(
            HttpMethod.Get,
            "/hr/employees",
            organizations: "org-a",
            selectedOrganization: "org-somebody-elses"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ReasonCodes.OrganizationNotAMember, await ReasonCode(response));
        Assert.False(_fixture.Upstream.WasCalled);
    }

    [Fact]
    public async Task An_ambiguous_organization_is_rejected()
    {
        var response = await _fixture.Client.SendAsync(ProxyTestFixture.Request(
            HttpMethod.Get,
            "/hr/employees",
            organizations: "org-a,org-b",
            selectedOrganization: null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ReasonCodes.OrganizationAmbiguous, await ReasonCode(response));
    }

    [Fact]
    public async Task An_error_response_carries_the_correlation_identifier()
    {
        _fixture.Authorization.AlwaysDeny();

        var request = ProxyTestFixture.Request(HttpMethod.Get, "/hr/employees");
        request.Headers.Add("X-Correlation-Id", "trace-me");

        var response = await _fixture.Client.SendAsync(request);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("trace-me", document.RootElement.GetProperty("correlationId").GetString());
    }

    [Fact]
    public async Task An_error_response_exposes_no_internal_detail()
    {
        _fixture.Authorization.AlwaysUnavailable();

        var response = await _fixture.Client.SendAsync(
            ProxyTestFixture.Request(HttpMethod.Get, "/hr/employees"));

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Exception", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("   at ", body, StringComparison.Ordinal);
        Assert.DoesNotContain(_fixture.Upstream.BaseAddress, body, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<string?> ReasonCode(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("reasonCode").GetString();
    }
}
