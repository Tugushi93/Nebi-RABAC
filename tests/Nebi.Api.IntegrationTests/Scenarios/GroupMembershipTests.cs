using System.Net;
using System.Text.Json;
using Nebi.Api.IntegrationTests.Infrastructure;

namespace Nebi.Api.IntegrationTests.Scenarios;

/// <summary>
/// The group membership surface: who is in a group, and the rules for putting them in and out.
/// </summary>
/// <remarks>
/// Membership is the only way access is given in this model — a user holds a permission because
/// a group they are in carries a role that carries it — so these three endpoints are where access
/// is actually granted and revoked, and every rule here is a rule about who may assignment what.
/// </remarks>
public class GroupMembershipTests : IAsyncLifetime
{
    private const string CrmOperators = "grp-a-crm-operators";

    private readonly NebiApiTestEnvironment _environment = new();

    public Task InitializeAsync() => _environment.InitializeAsync();

    public Task DisposeAsync() => _environment.DisposeAsync();

    // ---- reading members ----------------------------------------------------------------------

    [Fact]
    public async Task The_members_of_a_group_can_be_read_with_directory_read()
    {
        var response = await _environment.Admin.SendAsync(
            _environment.AdminCall(HttpMethod.Get, Members(CrmOperators), Context()));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var members = (await _environment.ReadJsonAsync(response)).EnumerateArray().ToList();
        var userIds = members.Select(member => member.GetProperty("userId").GetString()).ToList();

        Assert.Equal(["user-dato", "user-nino"], userIds);

        var nino = members.Single(member => member.GetProperty("userId").GetString() == "user-nino");

        Assert.Equal("Active", nino.GetProperty("status").GetString());
        Assert.True(nino.GetProperty("activeOrganizationMember").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(nino.GetProperty("displayName").GetString()));
    }

    [Fact]
    public async Task A_group_of_another_product_is_not_this_contexts_to_read()
    {
        // grp-a-hr-managers is an HR group. Reading it through the CRM context would leak the
        // membership of a product this context does not administer.
        var response = await _environment.Admin.SendAsync(
            _environment.AdminCall(HttpMethod.Get, Members("grp-a-hr-managers"), Context()));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Reading_members_needs_an_administrator()
    {
        var response = await _environment.Admin.SendAsync(
            _environment.AdminCall(HttpMethod.Get, Members(CrmOperators), Context(), actor: "user-bidzina"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ---- adding ---------------------------------------------------------------------------------

    [Fact]
    public async Task A_member_is_added_successfully()
    {
        var response = await AddAsync("user-bidzina");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var members = await MemberIdsAsync();

        Assert.Contains("user-bidzina", members);
    }

    [Fact]
    public async Task A_duplicate_membership_is_refused()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await AddAsync("user-bidzina")).StatusCode);

        var again = await AddAsync("user-bidzina");

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);

        // Refused, and nothing duplicated behind it.
        Assert.Single(await MemberIdsAsync(), userId => userId == "user-bidzina");
    }

    [Fact]
    public async Task An_administrator_without_group_manage_cannot_add_anyone()
    {
        var response = await AddAsync("user-bidzina", actor: "user-bidzina");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.DoesNotContain("user-bidzina", await MemberIdsAsync());
    }

    [Fact]
    public async Task A_user_of_another_organization_cannot_be_added()
    {
        // Mariam belongs to org-b only. The group belongs to org-a. Membership of the group would
        // be access in an organization she is not in.
        var response = await AddAsync("user-mariam");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain("user-mariam", await MemberIdsAsync());
    }

    [Fact]
    public async Task A_disabled_user_cannot_be_added()
    {
        // Ana is an active member of org-a but a disabled account. The decision would refuse her
        // anyway; what is refused here is leaving a membership that goes live unreviewed the
        // moment the account is re-enabled.
        var response = await AddAsync("user-ana");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain("user-ana", await MemberIdsAsync());
    }

    [Fact]
    public async Task An_administrator_cannot_add_themselves()
    {
        // The existing escalation guard: granting yourself what a group holds turns the right to
        // administer access into the right to hold it.
        var response = await AddAsync("user-keti");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.DoesNotContain("user-keti", await MemberIdsAsync());
    }

    [Fact]
    public async Task A_user_who_does_not_exist_is_not_found()
    {
        var response = await AddAsync("user-nobody");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---- removing -------------------------------------------------------------------------------

    [Fact]
    public async Task A_member_is_removed_successfully()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await AddAsync("user-bidzina")).StatusCode);

        var response = await RemoveAsync("user-bidzina");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.DoesNotContain("user-bidzina", await MemberIdsAsync());
    }

    [Fact]
    public async Task Removing_someone_who_is_not_a_member_is_not_found()
    {
        var response = await RemoveAsync("user-bidzina");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task An_administrator_without_group_manage_cannot_remove_anyone()
    {
        var response = await RemoveAsync("user-nino", actor: "user-bidzina");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("user-nino", await MemberIdsAsync());
    }

    // ---- audit -------------------------------------------------------------------------------

    [Fact]
    public async Task Both_changes_are_recorded_in_the_audit_trail()
    {
        await AddAsync("user-bidzina");
        await RemoveAsync("user-bidzina");

        var audit = await _environment.Admin.SendAsync(
            _environment.AdminCall(HttpMethod.Get, "/audit", NebiApiTestEnvironment.Context("crm", "org-a")));

        Assert.Equal(HttpStatusCode.OK, audit.StatusCode);

        var records = (await _environment.ReadJsonAsync(audit)).EnumerateArray().ToList();

        var added = records.First(record => record.GetProperty("action").GetString() == "group.member.added");
        var removed = records.First(record => record.GetProperty("action").GetString() == "group.member.removed");

        Assert.Equal(CrmOperators, added.GetProperty("entityId").GetString());
        Assert.Equal("user-bidzina", added.GetProperty("newValue").GetString());
        Assert.Equal("user-keti", added.GetProperty("actorId").GetString());

        Assert.Equal(CrmOperators, removed.GetProperty("entityId").GetString());
        Assert.Equal("user-bidzina", removed.GetProperty("previousValue").GetString());
    }

    [Fact]
    public async Task A_refused_change_is_not_recorded()
    {
        var before = await AuditCountAsync();

        // Each of these is refused for a different reason, and none of them is a change.
        await AddAsync("user-mariam");
        await AddAsync("user-ana");
        await AddAsync("user-bidzina", actor: "user-bidzina");
        await RemoveAsync("user-bidzina");

        Assert.Equal(before, await AuditCountAsync());
    }

    // ---- helpers ---------------------------------------------------------------------------------

    /// <summary>The product and organization every one of these operations runs in.</summary>
    private static ProductRoute Context() => NebiApiTestEnvironment.Context("crm", "org-a");

    /// <summary>The membership collection of one group, as the REST surface addresses it.</summary>
    private static string Members(string groupId) => "/groups/" + groupId + "/members";

    private Task<HttpResponseMessage> AddAsync(string userId, string actor = "user-keti")
        => _environment.Admin.SendAsync(_environment.AdminCall(
            HttpMethod.Put,
            Members(CrmOperators) + "/" + userId,
            Context(),
            actor: actor));

    private Task<HttpResponseMessage> RemoveAsync(string userId, string actor = "user-keti")
        => _environment.Admin.SendAsync(_environment.AdminCall(
            HttpMethod.Delete,
            Members(CrmOperators) + "/" + userId,
            Context(),
            actor: actor));

    private async Task<List<string?>> MemberIdsAsync()
    {
        var response = await _environment.Admin.SendAsync(
            _environment.AdminCall(HttpMethod.Get, Members(CrmOperators), Context()));

        response.EnsureSuccessStatusCode();

        return [.. (await _environment.ReadJsonAsync(response))
            .EnumerateArray()
            .Select(member => member.GetProperty("userId").GetString())];
    }

    private async Task<int> AuditCountAsync()
    {
        var response = await _environment.Admin.SendAsync(
            _environment.AdminCall(HttpMethod.Get, "/audit", NebiApiTestEnvironment.Context("crm", "org-a")));

        response.EnsureSuccessStatusCode();

        return (await _environment.ReadJsonAsync(response)).GetArrayLength();
    }
}
