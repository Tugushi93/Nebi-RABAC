using System.Net;
using System.Text.Json;
using System.Text;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Proxy.IntegrationTests.Infrastructure;

namespace Nebi.Authorization.Proxy.IntegrationTests;

/// <summary>
/// Client → proxy → Authorization Service → decision → product, with every hop a real server.
/// </summary>
/// <remarks>
/// The seeded identities and their expected outcomes are documented in the README. These tests
/// are the executable form of that table.
/// </remarks>
public class EndToEndTests : IAsyncLifetime
{
    private readonly EndToEndFixture _fixture = new();

    public Task InitializeAsync() => _fixture.InitializeAsync();

    public Task DisposeAsync() => _fixture.DisposeAsync();

    // ---- allowed requests reach the product ----------------------------------------------------

    [Fact]
    public async Task A_granted_non_scoped_permission_is_forwarded()
    {
        // Nino is an HR Manager in org-a; hr.employee.list carries no scope requirement.
        var response = await _fixture.Client.SendAsync(Request(HttpMethod.Get, "/hr/employees", "user-nino", "org-a"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(_fixture.Upstream.WasCalled);
        Assert.Equal("/employees", _fixture.Upstream.LastRequest!.Path);
    }

    [Fact]
    public async Task A_scoped_permission_inside_the_scope_is_forwarded()
    {
        // emp-a-finance-1 is in the Finance department, which is Nino's reach.
        var response = await _fixture.Client.SendAsync(
            Request(HttpMethod.Put, "/hr/employees/emp-a-finance-1", "user-nino", "org-a",
                content: new StringContent("""{"title":"Senior Analyst"}""", Encoding.UTF8, "application/json")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("/employees/emp-a-finance-1", _fixture.Upstream.LastRequest!.Path);
    }

    [Fact]
    public async Task The_method_body_and_query_string_survive_the_whole_chain()
    {
        const string body = """{"reason":"annual leave","days":3}""";

        var response = await _fixture.Client.SendAsync(Request(
            HttpMethod.Post,
            "/hr/employees/emp-a-finance-1/vacations/99/approve?notify=true",
            "user-nino",
            "org-a",
            content: new StringContent(body, Encoding.UTF8, "application/json")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var forwarded = _fixture.Upstream.LastRequest!;
        Assert.Equal("POST", forwarded.Method);
        Assert.Equal("/employees/emp-a-finance-1/vacations/99/approve", forwarded.Path);
        Assert.Equal("?notify=true", forwarded.QueryString);
        Assert.Equal(body, forwarded.Body);
    }

    [Fact]
    public async Task The_decided_identity_reaches_the_product()
    {
        await _fixture.Client.SendAsync(Request(HttpMethod.Get, "/hr/employees", "user-nino", "org-a"));

        var forwarded = _fixture.Upstream.LastRequest!;
        Assert.Equal("user-nino", forwarded.Header("X-Nebi-User-Id"));
        Assert.Equal("org-a", forwarded.Header("X-Nebi-Organization-Id"));
        Assert.Equal("hr", forwarded.Header("X-Nebi-Product-Id"));
        Assert.Equal("hr.employee.list", forwarded.Header("X-Nebi-Permission-Key"));
    }

    // ---- denied requests never reach the product -------------------------------------------------

    [Fact]
    public async Task A_target_outside_the_scope_is_refused_and_never_forwarded()
    {
        // emp-a-it-1 is in IT; Nino reaches Finance only.
        var response = await _fixture.Client.SendAsync(
            Request(HttpMethod.Put, "/hr/employees/emp-a-it-1", "user-nino", "org-a",
                content: new StringContent("{}", Encoding.UTF8, "application/json")));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ReasonCodes.TargetOutsideScope, await ReasonCode(response));
        Assert.False(_fixture.Upstream.WasCalled);
    }

    [Fact]
    public async Task A_permission_the_user_does_not_hold_is_refused_and_never_forwarded()
    {
        // Nino is a CRM Operator: she can list customers but not create them.
        var response = await _fixture.Client.SendAsync(
            Request(HttpMethod.Post, "/crm/customers", "user-nino", "org-a",
                content: new StringContent("{}", Encoding.UTF8, "application/json")));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ReasonCodes.NoGrant, await ReasonCode(response));
        Assert.False(_fixture.Upstream.WasCalled);
    }

    [Fact]
    public async Task The_same_endpoint_is_forwarded_for_a_user_who_does_hold_it()
    {
        // The counterpart to the case above, on the same route: Dato is a CRM Administrator.
        var response = await _fixture.Client.SendAsync(
            Request(HttpMethod.Post, "/crm/customers", "user-dato", "org-a",
                content: new StringContent("{}", Encoding.UTF8, "application/json")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(_fixture.Upstream.WasCalled);
    }

    [Fact]
    public async Task A_permission_held_in_one_organization_is_refused_in_another()
    {
        // Giorgi belongs to org-b but has no groups there.
        var inOrgA = await _fixture.Client.SendAsync(
            Request(HttpMethod.Get, "/hr/employees", "user-giorgi", "org-a", "org-a,org-b"));

        Assert.Equal(HttpStatusCode.OK, inOrgA.StatusCode);

        var inOrgB = await _fixture.Client.SendAsync(
            Request(HttpMethod.Get, "/hr/employees", "user-giorgi", "org-b", "org-a,org-b"));

        Assert.Equal(HttpStatusCode.Forbidden, inOrgB.StatusCode);
        Assert.Equal(ReasonCodes.NoGrant, await ReasonCode(inOrgB));
    }

    [Fact]
    public async Task A_disabled_user_is_refused_and_never_forwarded()
    {
        var response = await _fixture.Client.SendAsync(
            Request(HttpMethod.Put, "/hr/employees/emp-a-finance-1", "user-ana", "org-a",
                content: new StringContent("{}", Encoding.UTF8, "application/json")));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ReasonCodes.UserDisabled, await ReasonCode(response));
        Assert.False(_fixture.Upstream.WasCalled);
    }

    [Fact]
    public async Task An_organization_the_token_asserts_but_the_service_denies_is_refused()
    {
        // The test identity happily claims org-b for Nino. The proxy accepts the claim as a
        // selection, and the Authorization Service refuses it on the membership record.
        var response = await _fixture.Client.SendAsync(
            Request(HttpMethod.Get, "/hr/employees", "user-nino", "org-b", "org-a,org-b"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ReasonCodes.OrganizationNotAMember, await ReasonCode(response));
        Assert.False(_fixture.Upstream.WasCalled);
    }

    [Fact]
    public async Task A_permission_held_with_no_configured_reach_is_refused()
    {
        var response = await _fixture.Client.SendAsync(
            Request(HttpMethod.Put, "/hr/employees/emp-a-finance-1", "user-tamar", "org-a",
                content: new StringContent("{}", Encoding.UTF8, "application/json")));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ReasonCodes.NoScopeRow, await ReasonCode(response));
        Assert.False(_fixture.Upstream.WasCalled);
    }

    [Fact]
    public async Task A_permission_from_one_grant_is_not_combined_with_a_scope_from_another()
    {
        // Zura holds the update permission through a grant with no reach, and reaches the IT
        // department through a grant that cannot update. Over the whole chain, that is a refusal.
        var response = await _fixture.Client.SendAsync(
            Request(HttpMethod.Put, "/hr/employees/emp-a-it-1", "user-zura", "org-a",
                content: new StringContent("{}", Encoding.UTF8, "application/json")));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ReasonCodes.NoScopeRow, await ReasonCode(response));
        Assert.False(_fixture.Upstream.WasCalled);
    }

    [Fact]
    public async Task A_target_in_another_organization_is_refused()
    {
        var response = await _fixture.Client.SendAsync(
            Request(HttpMethod.Put, "/hr/employees/emp-b-finance-1", "user-nino", "org-a",
                content: new StringContent("{}", Encoding.UTF8, "application/json")));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ReasonCodes.TargetOutsideScope, await ReasonCode(response));
        Assert.False(_fixture.Upstream.WasCalled);
    }

    [Fact]
    public async Task A_scoped_route_reached_without_its_identifier_is_refused_before_any_decision()
    {
        // "/reports/{employeeId?}" matches with no identifier. The proxy stops it, so the
        // Authorization Service is never asked.
        var response = await _fixture.Client.SendAsync(
            Request(HttpMethod.Get, "/hr/reports", "user-nino", "org-a"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ReasonCodes.ResourceTargetMissing, await ReasonCode(response));
        Assert.False(_fixture.Upstream.WasCalled);
    }

    [Fact]
    public async Task The_same_route_with_an_in_scope_identifier_is_forwarded()
    {
        var response = await _fixture.Client.SendAsync(
            Request(HttpMethod.Get, "/hr/reports/emp-a-finance-1", "user-nino", "org-a"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("/reports/emp-a-finance-1", _fixture.Upstream.LastRequest!.Path);
    }

    [Fact]
    public async Task An_unauthenticated_request_is_refused_before_any_decision()
    {
        var response = await _fixture.Client.GetAsync("/hr/employees");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(_fixture.Upstream.WasCalled);
    }

    [Fact]
    public async Task A_disabled_product_is_refused_before_any_decision()
    {
        var response = await _fixture.Client.SendAsync(
            Request(HttpMethod.Get, "/legacy/reports", "user-nino", "org-a"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ReasonCodes.ProductDisabled, await ReasonCode(response));
        Assert.False(_fixture.Upstream.WasCalled);
    }

    [Fact]
    public async Task A_protected_route_with_no_permission_metadata_is_refused_before_any_decision()
    {
        var response = await _fixture.Client.SendAsync(
            Request(HttpMethod.Get, "/hr/payroll/secrets", "user-nino", "org-a"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ReasonCodes.PermissionMetadataMissing, await ReasonCode(response));
        Assert.False(_fixture.Upstream.WasCalled);
    }

    // ---- the decision is reached in process --------------------------------------------------------

    [Fact]
    public void The_proxy_reaches_the_Authorization_module_without_an_HTTP_hop()
    {
        // Both are modules of this application, so the decision is a method call. If this ever
        // became an HTTP client again it would be a deployment decision made by accident.
        var provider = _fixture.DecisionProvider;

        Assert.Equal("InProcessAuthorizationDecisionProvider", provider.GetType().Name);
        Assert.StartsWith("Nebi.Api", provider.GetType().Namespace);
    }

    // ---- the internal decision contract -------------------------------------------------------------

    [Fact]
    public async Task The_Authorization_Service_answers_the_contract_the_proxy_sends()
    {
        using var direct = new HttpClient { BaseAddress = new Uri(_fixture.ApplicationAddress) };

        var response = await direct.PostAsync(
            "/authz/decide",
            new StringContent(
                """
                {
                  "userId": "user-nino",
                  "organizationId": "org-a",
                  "productId": "hr",
                  "permissionKey": "hr.employee.update",
                  "correlationId": "contract-check",
                  "target": { "type": "Person", "id": "emp-a-finance-1" }
                }
                """,
                Encoding.UTF8,
                "application/json"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;

        Assert.True(root.GetProperty("allowed").GetBoolean());
        Assert.Equal("allowed", root.GetProperty("reason").GetString());
        Assert.Equal("contract-check", root.GetProperty("correlationId").GetString());
    }

    [Fact]
    public async Task An_incomplete_decision_request_is_not_answered_with_a_verdict()
    {
        using var direct = new HttpClient { BaseAddress = new Uri(_fixture.ApplicationAddress) };

        var response = await direct.PostAsync(
            "/authz/decide",
            new StringContent("""{"userId":"user-nino"}""", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static HttpRequestMessage Request(
        HttpMethod method,
        string path,
        string userId,
        string organization,
        string? memberships = null,
        HttpContent? content = null)
        => ProxyTestFixture.Request(
            method,
            path,
            user: userId,
            organizations: memberships ?? organization,
            selectedOrganization: organization,
            content: content);

    private static async Task<string?> ReasonCode(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("reasonCode").GetString();
    }
}
