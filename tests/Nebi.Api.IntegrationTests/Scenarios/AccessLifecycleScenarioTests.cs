using System.Net;
using System.Text;
using Nebi.Api.IntegrationTests.Infrastructure;

namespace Nebi.Api.IntegrationTests.Scenarios;

/// <summary>
/// The scenarios from the phase brief, each driven through the real Access Management API, the
/// real engine, the real proxy and the real YARP forwarder.
/// </summary>
/// <remarks>
/// Forwarding is never asserted from a status code alone. The destination records what arrives,
/// so "was it forwarded" is answered by whether the request got there.
/// </remarks>
public class AccessLifecycleScenarioTests : IAsyncLifetime
{
    private readonly NebiApiTestEnvironment _environment = new();

    public Task InitializeAsync() => _environment.InitializeAsync();

    public Task DisposeAsync() => _environment.DisposeAsync();

    // ---- Scenario A: grant access ---------------------------------------------------------------

    [Fact]
    public async Task A_granting_access_turns_a_refused_request_into_a_forwarded_one()
    {
        // 1 and 2. Levan has no CRM access, so the proxy refuses and forwards nothing.
        var before = await _environment.Proxy.SendAsync(
            _environment.ProductRequest(HttpMethod.Get, "/crm/customers", "user-levan"));

        Assert.Equal(HttpStatusCode.Forbidden, before.StatusCode);
        Assert.False(_environment.Forwarded);

        // 3 to 5. The Access Manager builds the access out of ordinary parts.
        await AssertSucceeds(_environment.Admin.SendAsync(_environment.AdminPost(
            "/groups/create",
            new { productId = "crm", organizationId = "org-a", name = "CRM Readers", groupId = "grp-a-crm-readers" })));

        await AssertSucceeds(_environment.Admin.SendAsync(_environment.AdminPost(
            "/roles/create",
            new { productId = "crm", organizationId = "org-a", name = "CRM Reader", roleId = "role-crm-reader" })));

        await AssertSucceeds(_environment.Admin.SendAsync(_environment.AdminPost(
            "/permissions/attach-to-role",
            new { productId = "crm", organizationId = "org-a", roleId = "role-crm-reader", permissionKey = "crm.customer.list" })));

        await AssertSucceeds(_environment.Admin.SendAsync(_environment.AdminPost(
            "/assignments/assign-role",
            new { productId = "crm", organizationId = "org-a", groupId = "grp-a-crm-readers", roleId = "role-crm-reader" })));

        await AssertSucceeds(_environment.Admin.SendAsync(_environment.AdminPost(
            "/groups/add-member",
            new { productId = "crm", organizationId = "org-a", groupId = "grp-a-crm-readers", userId = "user-levan" })));

        // 6 to 8. The same request now reaches the product.
        var after = await _environment.Proxy.SendAsync(
            _environment.ProductRequest(HttpMethod.Get, "/crm/customers", "user-levan"));

        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        Assert.Contains("/customers", _environment.ForwardedPaths);
    }

    // ---- Scenario B: revoke access ----------------------------------------------------------------

    [Fact]
    public async Task B_revoking_a_membership_stops_the_request_reaching_the_product()
    {
        // 1 and 2. Nino is a CRM Operator and her request is forwarded.
        var before = await _environment.Proxy.SendAsync(
            _environment.ProductRequest(HttpMethod.Get, "/crm/customers", "user-nino"));

        Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        Assert.True(_environment.Forwarded);

        // 3. The Access Manager removes her from the group.
        await AssertSucceeds(_environment.Admin.SendAsync(_environment.AdminPost(
            "/groups/remove-member",
            new { productId = "crm", organizationId = "org-a", groupId = "grp-a-crm-operators", userId = "user-nino" })));

        _environment.ClearForwarded();

        // 4 to 6. The same request is refused, and nothing reaches the product.
        var after = await _environment.Proxy.SendAsync(
            _environment.ProductRequest(HttpMethod.Get, "/crm/customers", "user-nino"));

        Assert.Equal(HttpStatusCode.Forbidden, after.StatusCode);
        Assert.False(_environment.Forwarded);
    }

    [Fact]
    public async Task B_revoking_a_role_assignment_has_the_same_effect()
    {
        Assert.Equal(HttpStatusCode.OK, (await _environment.Proxy.SendAsync(
            _environment.ProductRequest(HttpMethod.Post, "/crm/customers", "user-dato",
                content: new StringContent("{}", Encoding.UTF8, "application/json")))).StatusCode);

        await AssertSucceeds(_environment.Admin.SendAsync(_environment.AdminPost(
            "/assignments/remove-role",
            new { productId = "crm", organizationId = "org-a", groupId = "grp-a-crm-admins", roleId = "role-crm-administrator" })));

        _environment.ClearForwarded();

        var after = await _environment.Proxy.SendAsync(
            _environment.ProductRequest(HttpMethod.Post, "/crm/customers", "user-dato",
                content: new StringContent("{}", Encoding.UTF8, "application/json")));

        Assert.Equal(HttpStatusCode.Forbidden, after.StatusCode);
        Assert.False(_environment.Forwarded);
    }

    // ---- Scenario C: HR scope ----------------------------------------------------------------------

    [Fact]
    public async Task C_changing_the_scope_of_a_grant_changes_what_the_product_receives()
    {
        // 1 to 4. Nino reaches Finance. The IT employee is refused.
        var finance = await _environment.Proxy.SendAsync(Update("emp-a-finance-1"));
        Assert.Equal(HttpStatusCode.OK, finance.StatusCode);
        Assert.Contains("/employees/emp-a-finance-1", _environment.ForwardedPaths);

        _environment.ClearForwarded();

        var it = await _environment.Proxy.SendAsync(Update("emp-a-it-1"));
        Assert.Equal(HttpStatusCode.Forbidden, it.StatusCode);
        Assert.Equal("target_outside_scope", await ReasonCode(it));
        Assert.False(_environment.Forwarded);

        // 5. The Access Manager moves the reach to IT.
        await AssertSucceeds(_environment.Admin.SendAsync(_environment.AdminPost(
            "/scopes/configure",
            new
            {
                productId = "hr",
                organizationId = "org-a",
                grantId = "grant-a-hr-manager",
                scopes = new[] { new { kind = "DirectoryGroup", value = "dg-a-it" } }
            })));

        _environment.ClearForwarded();

        // 6. Decisions follow the new configuration, in both directions.
        Assert.Equal(HttpStatusCode.OK, (await _environment.Proxy.SendAsync(Update("emp-a-it-1"))).StatusCode);
        Assert.Contains("/employees/emp-a-it-1", _environment.ForwardedPaths);

        var nowRefused = await _environment.Proxy.SendAsync(Update("emp-a-finance-1"));
        Assert.Equal(HttpStatusCode.Forbidden, nowRefused.StatusCode);
    }

    [Fact]
    public async Task C_removing_the_scope_leaves_the_permission_reaching_nothing()
    {
        await AssertSucceeds(_environment.Admin.SendAsync(_environment.AdminPost(
            "/scopes/remove",
            new { productId = "hr", organizationId = "org-a", grantId = "grant-a-hr-manager" })));

        _environment.ClearForwarded();

        var refused = await _environment.Proxy.SendAsync(Update("emp-a-finance-1"));

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal("no_scope_row", await ReasonCode(refused));
        Assert.False(_environment.Forwarded);

        // A non-scoped permission of the same role is unaffected: it never consulted scope.
        var list = await _environment.Proxy.SendAsync(
            _environment.ProductRequest(HttpMethod.Get, "/hr/employees", "user-nino"));

        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
    }

    // ---- Scenario D: organization isolation -----------------------------------------------------------

    [Fact]
    public async Task D_access_in_one_organization_is_not_access_in_another()
    {
        // Giorgi belongs to both organizations and has HR groups only in org-a.
        var inOrgA = await _environment.Proxy.SendAsync(_environment.ProductRequest(
            HttpMethod.Get, "/hr/employees", "user-giorgi", "org-a", "org-a,org-b"));

        Assert.Equal(HttpStatusCode.OK, inOrgA.StatusCode);

        _environment.ClearForwarded();

        var inOrgB = await _environment.Proxy.SendAsync(_environment.ProductRequest(
            HttpMethod.Get, "/hr/employees", "user-giorgi", "org-b", "org-a,org-b"));

        Assert.Equal(HttpStatusCode.Forbidden, inOrgB.StatusCode);
        Assert.Equal("no_grant", await ReasonCode(inOrgB));
        Assert.False(_environment.Forwarded);
    }

    [Fact]
    public async Task D_a_cross_organization_assignment_is_rejected()
    {
        // Mariam belongs to org-b only. Placing her in an org-a group would hand her access
        // across a boundary nothing else would stop.
        var response = await _environment.Admin.SendAsync(_environment.AdminPost(
            "/groups/add-member",
            new { productId = "hr", organizationId = "org-a", groupId = "grp-a-hr-viewers", userId = "user-mariam" }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = await _environment.ReadJsonAsync(response);
        Assert.Contains("no active membership", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task D_an_administrator_of_one_organization_cannot_change_another()
    {
        var response = await _environment.Admin.SendAsync(_environment.AdminPost(
            "/groups/create",
            new { productId = "hr", organizationId = "org-b", name = "Nope", groupId = "grp-nope" },
            actor: "user-keti",
            organizations: "org-a,org-b"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ---- Scenario E: product isolation ------------------------------------------------------------------

    [Fact]
    public async Task E_HR_access_does_not_expose_Chat_permissions()
    {
        var hrAccess = await _environment.Admin.SendAsync(_environment.AdminPost(
            "/users/get-access",
            new { productId = "hr", organizationId = "org-a", userId = "user-nino" }));

        Assert.Equal(HttpStatusCode.OK, hrAccess.StatusCode);

        var payload = await _environment.ReadJsonAsync(hrAccess);
        var keys = payload.GetProperty("permissionKeys").EnumerateArray().Select(key => key.GetString()!).ToArray();

        Assert.NotEmpty(keys);
        Assert.All(keys, key => Assert.StartsWith("hr.", key));

        var chatAccess = await _environment.Admin.SendAsync(_environment.AdminPost(
            "/users/get-access",
            new { productId = "chat", organizationId = "org-a", userId = "user-nino" }));

        var chatPayload = await _environment.ReadJsonAsync(chatAccess);
        Assert.Empty(chatPayload.GetProperty("permissionKeys").EnumerateArray());
    }

    [Fact]
    public async Task E_a_permission_of_another_product_cannot_be_attached_to_a_role()
    {
        var response = await _environment.Admin.SendAsync(_environment.AdminPost(
            "/permissions/attach-to-role",
            new { productId = "crm", organizationId = "org-a", roleId = "role-crm-operator", permissionKey = "hr.employee.read" }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- Scenario F: audit --------------------------------------------------------------------------------

    [Fact]
    public async Task F_a_change_is_audited_and_the_decision_reflects_it()
    {
        await AssertSucceeds(_environment.Admin.SendAsync(_environment.AdminPost(
            "/groups/remove-member",
            new { productId = "crm", organizationId = "org-a", groupId = "grp-a-crm-operators", userId = "user-nino" })));

        var audit = await _environment.Admin.SendAsync(_environment.AdminPost(
            "/audit/list",
            new { productId = "crm", organizationId = "org-a" }));

        Assert.Equal(HttpStatusCode.OK, audit.StatusCode);

        var records = (await _environment.ReadJsonAsync(audit)).EnumerateArray().ToArray();
        var entry = records.First(record => record.GetProperty("action").GetString() == "group.member.removed");

        Assert.Equal("user-keti", entry.GetProperty("actorId").GetString());
        Assert.Equal("crm", entry.GetProperty("productId").GetString());
        Assert.Equal("org-a", entry.GetProperty("organizationId").GetString());
        Assert.Equal("user-nino", entry.GetProperty("previousValue").GetString());

        _environment.ClearForwarded();

        var refused = await _environment.Proxy.SendAsync(
            _environment.ProductRequest(HttpMethod.Get, "/crm/customers", "user-nino"));

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.False(_environment.Forwarded);
    }

    [Fact]
    public async Task F_the_audit_is_only_readable_with_the_audit_permission()
    {
        var response = await _environment.Admin.SendAsync(_environment.AdminPost(
            "/audit/list",
            new { productId = "crm", organizationId = "org-a" },
            actor: "user-bidzina"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ---- helpers -----------------------------------------------------------------------------------------

    private HttpRequestMessage Update(string employeeId)
        => _environment.ProductRequest(
            HttpMethod.Put,
            "/hr/employees/" + employeeId,
            "user-nino",
            content: new StringContent("""{"title":"Changed"}""", Encoding.UTF8, "application/json"));

    private async Task<string?> ReasonCode(HttpResponseMessage response)
        => (await _environment.ReadJsonAsync(response)).GetProperty("reasonCode").GetString();

    private static async Task AssertSucceeds(Task<HttpResponseMessage> call)
    {
        var response = await call;

        Assert.True(
            response.IsSuccessStatusCode,
            $"{response.RequestMessage?.Method} {response.RequestMessage?.RequestUri?.PathAndQuery} returned " +
            $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }
}
