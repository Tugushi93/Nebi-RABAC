using System.Net;
using Nebi.Api.IntegrationTests.Infrastructure;

namespace Nebi.Api.IntegrationTests.Scenarios;

/// <summary>
/// The scenarios from the phase brief, each driven through the real Access Management API, the
/// real engine and the real decision endpoint.
/// </summary>
/// <remarks>
/// A scenario is a configuration change followed by the question a product gateway would ask:
/// <c>POST /authz/decide</c>. Nebi does not forward product traffic, so the verdict on the wire
/// is the whole observable effect of a change — which is what each of these asserts.
/// </remarks>
public class AccessLifecycleScenarioTests : IAsyncLifetime
{
    private readonly NebiApiTestEnvironment _environment = new();

    public Task InitializeAsync() => _environment.InitializeAsync();

    public Task DisposeAsync() => _environment.DisposeAsync();

    // ---- Scenario A: assignment access ---------------------------------------------------------------

    [Fact]
    public async Task A_granting_access_turns_a_refusal_into_an_allow()
    {
        // 1 and 2. Levan has no CRM access, so the engine holds nothing to allow him with.
        var before = await ListCustomers("user-levan");

        Assert.False(before.Allowed);
        Assert.Equal("no_grant", before.Reason);

        // 3 to 5. The Access Manager builds the access out of ordinary parts.
        await AssertSucceeds(_environment.Admin.SendAsync(_environment.AdminCall(
            HttpMethod.Post,
            "/groups",
            NebiApiTestEnvironment.Context("crm", "org-a"),
            new { name = "CRM Readers", groupId = "grp-a-crm-readers" })));

        await AssertSucceeds(_environment.Admin.SendAsync(_environment.AdminCall(
            HttpMethod.Post,
            "/roles",
            NebiApiTestEnvironment.Context("crm", "org-a"),
            new { name = "CRM Reader", roleId = "role-crm-reader" })));

        await AssertSucceeds(_environment.Admin.SendAsync(_environment.AdminCall(
            HttpMethod.Put,
            "/roles/role-crm-reader/permissions/crm.customer.list",
            NebiApiTestEnvironment.Context("crm", "org-a"))));

        await AssertSucceeds(_environment.Admin.SendAsync(_environment.AdminCall(
            HttpMethod.Put,
            "/groups/grp-a-crm-readers/roles/role-crm-reader",
            NebiApiTestEnvironment.Context("crm", "org-a"))));

        await AssertSucceeds(_environment.Admin.SendAsync(_environment.AdminCall(
            HttpMethod.Put,
            "/groups/grp-a-crm-readers/members/user-levan",
            NebiApiTestEnvironment.Context("crm", "org-a"))));

        // 6 to 8. The same question now gets a different answer, with no second sign-in anywhere.
        var after = await ListCustomers("user-levan");

        Assert.True(after.Allowed);
        Assert.Equal("allowed", after.Reason);
    }

    // ---- Scenario B: revoke access ----------------------------------------------------------------

    [Fact]
    public async Task B_revoking_a_membership_turns_the_allow_back_into_a_refusal()
    {
        // 1 and 2. Nino is a CRM Operator, so she is allowed.
        var before = await ListCustomers("user-nino");

        Assert.True(before.Allowed);

        // 3. The Access Manager removes her from the group.
        await AssertSucceeds(_environment.Admin.SendAsync(_environment.AdminCall(
            HttpMethod.Delete,
            "/groups/grp-a-crm-operators/members/user-nino",
            NebiApiTestEnvironment.Context("crm", "org-a"))));

        // 4 to 6. The next decision refuses her, and says why.
        var after = await ListCustomers("user-nino");

        Assert.False(after.Allowed);
        Assert.Equal("no_grant", after.Reason);
    }

    [Fact]
    public async Task B_revoking_a_role_assignment_has_the_same_effect()
    {
        var before = await _environment.DecideAsync("user-dato", "org-a", "crm", "crm.customer.create");

        Assert.True(before.Allowed);

        await AssertSucceeds(_environment.Admin.SendAsync(_environment.AdminCall(
            HttpMethod.Delete,
            "/groups/grp-a-crm-admins/roles/role-a-crm-administrator",
            NebiApiTestEnvironment.Context("crm", "org-a"))));

        var after = await _environment.DecideAsync("user-dato", "org-a", "crm", "crm.customer.create");

        Assert.False(after.Allowed);
        Assert.Equal("no_grant", after.Reason);
    }

    // ---- Scenario C: HR scope ----------------------------------------------------------------------

    [Fact]
    public async Task C_changing_the_scope_of_an_assignment_changes_the_decision()
    {
        // 1 to 4. Nino reaches Finance. The IT employee is refused.
        Assert.True((await Update("emp-a-finance-1")).Allowed);

        var it = await Update("emp-a-it-1");

        Assert.False(it.Allowed);
        Assert.Equal("target_outside_scope", it.Reason);

        // 5. The Access Manager moves the reach to IT.
        await AssertSucceeds(_environment.Admin.SendAsync(_environment.AdminCall(
            HttpMethod.Put,
            "/scopes/assignment-a-hr-manager",
            NebiApiTestEnvironment.Context("hr", "org-a"),
            new { scopes = new[] { new { kind = "DirectoryGroup", value = "dg-a-it" } } })));

        // 6. Decisions follow the new configuration, in both directions.
        Assert.True((await Update("emp-a-it-1")).Allowed);

        var nowRefused = await Update("emp-a-finance-1");

        Assert.False(nowRefused.Allowed);
        Assert.Equal("target_outside_scope", nowRefused.Reason);
    }

    [Fact]
    public async Task C_removing_the_scope_leaves_the_permission_reaching_nothing()
    {
        await AssertSucceeds(_environment.Admin.SendAsync(_environment.AdminCall(
            HttpMethod.Delete,
            "/scopes/assignment-a-hr-manager",
            NebiApiTestEnvironment.Context("hr", "org-a"))));

        var refused = await Update("emp-a-finance-1");

        Assert.False(refused.Allowed);
        Assert.Equal("no_scope_row", refused.Reason);

        // The one non-scoped permission of the same role is unaffected: it never consulted scope.
        var profile = await _environment.DecideAsync("user-nino", "org-a", "hr", "hr.profile.read");

        Assert.True(profile.Allowed);
    }

    // ---- Scenario D: organization isolation -----------------------------------------------------------

    [Fact]
    public async Task D_access_in_one_organization_is_not_access_in_another()
    {
        // Giorgi belongs to both organizations and has HR groups only in org-a. The organization
        // is part of the question, so the same user and permission answer differently.
        var inOrgA = await _environment.DecideAsync("user-giorgi", "org-a", "hr", "hr.profile.read");

        Assert.True(inOrgA.Allowed);

        var inOrgB = await _environment.DecideAsync("user-giorgi", "org-b", "hr", "hr.profile.read");

        Assert.False(inOrgB.Allowed);
        Assert.Equal("no_grant", inOrgB.Reason);
    }

    [Fact]
    public async Task D_a_cross_organization_assignment_is_rejected()
    {
        // Mariam belongs to org-b only. Placing her in an org-a group would hand her access
        // across a boundary nothing else would stop.
        var response = await _environment.Admin.SendAsync(_environment.AdminCall(
            HttpMethod.Put,
            "/groups/grp-a-hr-viewers/members/user-mariam",
            NebiApiTestEnvironment.Context("hr", "org-a")));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = await _environment.ReadJsonAsync(response);
        Assert.Contains("no active membership", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task D_an_administrator_of_one_organization_cannot_change_another()
    {
        var response = await _environment.Admin.SendAsync(_environment.AdminCall(
            HttpMethod.Post,
            "/groups",
            NebiApiTestEnvironment.Context("hr", "org-b"),
            new { name = "Nope", groupId = "grp-nope" },
            actor: "user-keti",
            organizations: "org-a,org-b"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ---- Scenario E: product isolation ------------------------------------------------------------------

    [Fact]
    public async Task E_HR_access_does_not_expose_Chat_permissions()
    {
        var hrAccess = await _environment.Admin.SendAsync(_environment.AdminCall(
            HttpMethod.Get,
            "/users/user-nino/access",
            NebiApiTestEnvironment.Context("hr", "org-a")));

        Assert.Equal(HttpStatusCode.OK, hrAccess.StatusCode);

        var payload = await _environment.ReadJsonAsync(hrAccess);
        var keys = payload.GetProperty("configuredPermissions").EnumerateArray()
            .Select(key => key.GetString()!).ToArray();
        var effective = payload.GetProperty("effectivePermissions").EnumerateArray()
            .Select(key => key.GetString()!).ToArray();

        Assert.NotEmpty(keys);
        Assert.All(keys, key => Assert.StartsWith("hr.", key));

        // Nino is active, a member, and every scope-bearing key she holds has a reach on the
        // assignment that carries it, so the two lists agree here.
        Assert.Equal(keys.OrderBy(key => key, StringComparer.Ordinal), effective.OrderBy(key => key, StringComparer.Ordinal));
        Assert.Equal("allowed", payload.GetProperty("reason").GetString());

        var chatAccess = await _environment.Admin.SendAsync(_environment.AdminCall(
            HttpMethod.Get,
            "/users/user-nino/access",
            NebiApiTestEnvironment.Context("chat", "org-a")));

        var chatPayload = await _environment.ReadJsonAsync(chatAccess);
        Assert.Empty(chatPayload.GetProperty("configuredPermissions").EnumerateArray());
        Assert.Empty(chatPayload.GetProperty("effectivePermissions").EnumerateArray());

        // The same isolation on the decision side: the product is part of the question.
        var chatDecision = await _environment.DecideAsync("user-nino", "org-a", "chat", "chat.message.send");

        Assert.False(chatDecision.Allowed);
        Assert.Equal("no_grant", chatDecision.Reason);
    }

    [Fact]
    public async Task E_a_permission_of_another_product_cannot_be_attached_to_a_role()
    {
        var response = await _environment.Admin.SendAsync(_environment.AdminCall(
            HttpMethod.Put,
            "/roles/role-a-crm-operator/permissions/hr.employee.read",
            NebiApiTestEnvironment.Context("crm", "org-a")));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- Scenario F: audit --------------------------------------------------------------------------------

    [Fact]
    public async Task F_a_change_is_audited_and_the_decision_reflects_it()
    {
        await AssertSucceeds(_environment.Admin.SendAsync(_environment.AdminCall(
            HttpMethod.Delete,
            "/groups/grp-a-crm-operators/members/user-nino",
            NebiApiTestEnvironment.Context("crm", "org-a"))));

        var audit = await _environment.Admin.SendAsync(_environment.AdminCall(
            HttpMethod.Get,
            "/audit",
            NebiApiTestEnvironment.Context("crm", "org-a")));

        Assert.Equal(HttpStatusCode.OK, audit.StatusCode);

        var records = (await _environment.ReadJsonAsync(audit)).EnumerateArray().ToArray();
        var entry = records.First(record => record.GetProperty("action").GetString() == "group.member.removed");

        Assert.Equal("user-keti", entry.GetProperty("actorId").GetString());
        Assert.Equal("crm", entry.GetProperty("productId").GetString());
        Assert.Equal("org-a", entry.GetProperty("organizationId").GetString());
        Assert.Equal("user-nino", entry.GetProperty("previousValue").GetString());

        var refused = await ListCustomers("user-nino");

        Assert.False(refused.Allowed);
        Assert.Equal("no_grant", refused.Reason);
    }

    [Fact]
    public async Task F_the_audit_is_only_readable_with_the_audit_permission()
    {
        var response = await _environment.Admin.SendAsync(_environment.AdminCall(
            HttpMethod.Get,
            "/audit",
            NebiApiTestEnvironment.Context("crm", "org-a"),
            actor: "user-bidzina"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ---- helpers -----------------------------------------------------------------------------------------

    private Task<DecisionAnswer> ListCustomers(string user)
        => _environment.DecideAsync(user, "org-a", "crm", "crm.customer.list");

    private Task<DecisionAnswer> Update(string employeeId)
        => _environment.DecideAsync("user-nino", "org-a", "hr", "hr.employee.update", "Person", employeeId);

    private static async Task AssertSucceeds(Task<HttpResponseMessage> call)
    {
        var response = await call;

        Assert.True(
            response.IsSuccessStatusCode,
            $"{response.RequestMessage?.Method} {response.RequestMessage?.RequestUri?.PathAndQuery} returned " +
            $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }
}
