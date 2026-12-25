using Nebi.Business.IntegrationTests.Clients;
using Nebi.Business.IntegrationTests.Fixtures;
using Reqnroll;

namespace Nebi.Business.IntegrationTests.StepDefinitions;

/// <summary>
/// Groups, roles, permissions, assignments and scope — the control plane.
/// </summary>
/// <remarks>
/// <para>
/// Every call carries the product and organization in the query string and whatever token the
/// current actor holds. A <c>When</c> step never checks whether the actor is allowed to do the
/// thing; it records what the API answered, and the Then steps assert it. That is what lets one
/// vocabulary serve both the happy path and the refusals.
/// </para>
/// <para>
/// A <c>Given</c> step is different: it is describing a world the scenario needs, not an action
/// under test, so each one <b>insists that the call succeeded</b>. A precondition that silently
/// failed would leave the scenario asserting against a world that was never built — the most
/// expensive kind of false positive, because it usually still produces the expected refusal.
/// </para>
/// <para>
/// Anything a scenario creates is remembered under a business label — "the role", "the group" —
/// and, where a scenario builds several of the same kind, under an explicit label it chooses
/// (<c>$managerAssignment</c>). Explicit labels are preferred in new scenarios: relying on "the
/// assignment" meaning the most recently created one makes a later edit change the meaning of an
/// earlier step with no syntactic signal.
/// </para>
/// </remarks>
[Binding]
public sealed class AccessManagementSteps
{
    private readonly ScenarioState _state;

    public AccessManagementSteps(ScenarioState state) => _state = state;

    // ---- groups ---------------------------------------------------------------------------------

    [When("a group {string} is created in {string} of {string}")]
    public Task WhenAGroupIsCreated(string name, string productId, string organization)
        => CreateGroupAsync(name, productId, organization, label: null);

    [When("a group {string} is created in {string} of {string} as {string}")]
    public Task WhenAGroupIsCreatedAs(string name, string productId, string organization, string label)
        => CreateGroupAsync(name, productId, organization, label);

    [Given("a group {string} exists in {string} of {string}")]
    public async Task GivenAGroupExists(string name, string productId, string organization)
    {
        await CreateGroupAsync(name, productId, organization, label: null);
        EnsurePrecondition($"creating group '{name}' in {productId} of {organization}");
    }

    [Given("a group {string} exists in {string} of {string} as {string}")]
    public async Task GivenAGroupExistsAs(string name, string productId, string organization, string label)
    {
        await CreateGroupAsync(name, productId, organization, label);
        EnsurePrecondition($"creating group '{name}' in {productId} of {organization}");
    }

    [When("group {string} is renamed to {string} in {string} of {string}")]
    public async Task WhenAGroupIsRenamed(string group, string name, string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Put,
            $"/groups/{_state.Resolve(group)}",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)),
            new { name });

    [When("group {string} is deleted in {string} of {string}")]
    public async Task WhenAGroupIsDeleted(string group, string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Delete,
            $"/groups/{_state.Resolve(group)}",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)));

    [When("group {string} is read in {string} of {string}")]
    public async Task WhenAGroupIsRead(string group, string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Get,
            $"/groups/{_state.Resolve(group)}",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)));

    [When("the groups of {string} in {string} are listed")]
    public async Task WhenTheGroupsAreListed(string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Get,
            "/groups",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)));

    // ---- group membership -------------------------------------------------------------------------

    [When("{string} is added to group {string} in {string} of {string}")]
    public Task WhenAUserIsAddedToAGroup(string userId, string group, string productId, string organization)
        => AddMemberAsync(userId, group, productId, organization);

    [Given("{string} is a member of group {string} in {string} of {string}")]
    public async Task GivenAUserIsAMember(string userId, string group, string productId, string organization)
    {
        await AddMemberAsync(userId, group, productId, organization);
        EnsurePrecondition($"adding '{userId}' to group '{group}'");
    }

    /// <summary>
    /// Membership of several groups at once, or of none.
    /// </summary>
    /// <remarks>
    /// For the outlines that vary which desks a person belongs to. "-" means no membership at
    /// all, which is a case worth stating rather than expressing by leaving the step out.
    /// </remarks>
    [Given("{string} is a member of the groups {string} in {string} of {string}")]
    public async Task GivenAUserIsAMemberOfSeveralGroups(
        string userId, string groups, string productId, string organization)
    {
        if (groups.Trim() is "-" or "")
        {
            return;
        }

        foreach (var group in PlatformSteps.Split(groups))
        {
            await AddMemberAsync(userId, group, productId, organization);
            EnsurePrecondition($"adding '{userId}' to group '{group}'");
        }
    }

    [When("{string} is removed from group {string} in {string} of {string}")]
    public async Task WhenAUserIsRemovedFromAGroup(string userId, string group, string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Delete,
            $"/groups/{_state.Resolve(group)}/members/{_state.Resolve(userId)}",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)));

    [When("the members of group {string} in {string} of {string} are listed")]
    public async Task WhenTheMembersAreListed(string group, string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Get,
            $"/groups/{_state.Resolve(group)}/members",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)));

    // ---- roles ------------------------------------------------------------------------------------

    [When("a custom role {string} is created in {string} of {string}")]
    public Task WhenACustomRoleIsCreated(string name, string productId, string organization)
        => CreateRoleAsync(name, productId, organization, permissionKeys: null, label: null);

    [When("a custom role {string} is created in {string} of {string} as {string}")]
    public Task WhenACustomRoleIsCreatedAs(string name, string productId, string organization, string label)
        => CreateRoleAsync(name, productId, organization, permissionKeys: null, label);

    [Given("a custom role {string} exists in {string} of {string}")]
    public async Task GivenACustomRoleExists(string name, string productId, string organization)
    {
        await CreateRoleAsync(name, productId, organization, permissionKeys: null, label: null);
        EnsurePrecondition($"creating role '{name}' in {productId} of {organization}");
    }

    [Given("a custom role {string} exists in {string} of {string} as {string}")]
    public async Task GivenACustomRoleExistsAs(string name, string productId, string organization, string label)
    {
        await CreateRoleAsync(name, productId, organization, permissionKeys: null, label);
        EnsurePrecondition($"creating role '{name}' in {productId} of {organization}");
    }

    [When("a custom role {string} is created in {string} of {string} with permissions {string}")]
    public Task WhenACustomRoleIsCreatedWithPermissions(
        string name, string productId, string organization, string permissionKeys)
        => CreateRoleAsync(name, productId, organization, permissionKeys, label: null);

    [Given("a custom role {string} exists in {string} of {string} with permissions {string}")]
    public async Task GivenACustomRoleExistsWithPermissions(
        string name, string productId, string organization, string permissionKeys)
    {
        await CreateRoleAsync(name, productId, organization, permissionKeys, label: null);
        EnsurePrecondition($"creating role '{name}' with [{permissionKeys}]");
    }

    [Given("a custom role {string} exists in {string} of {string} with permissions {string} as {string}")]
    public async Task GivenACustomRoleExistsWithPermissionsAs(
        string name, string productId, string organization, string permissionKeys, string label)
    {
        await CreateRoleAsync(name, productId, organization, permissionKeys, label);
        EnsurePrecondition($"creating role '{name}' with [{permissionKeys}]");
    }

    [When("role {string} is renamed to {string} in {string} of {string}")]
    public async Task WhenARoleIsRenamed(string role, string name, string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Put,
            $"/roles/{_state.Resolve(role)}",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)),
            new { name });

    [When("role {string} is deleted in {string} of {string}")]
    public async Task WhenARoleIsDeleted(string role, string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Delete,
            $"/roles/{_state.Resolve(role)}",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)));

    [When("role {string} is read in {string} of {string}")]
    public async Task WhenARoleIsRead(string role, string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Get,
            $"/roles/{_state.Resolve(role)}",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)));

    [When("the roles of {string} in {string} are listed")]
    public async Task WhenTheRolesAreListed(string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Get,
            "/roles",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)));

    // ---- role permissions ---------------------------------------------------------------------------

    [When("permission {string} is attached to role {string} in {string} of {string}")]
    public Task WhenAPermissionIsAttached(
        string permissionKey, string role, string productId, string organization)
        => AttachPermissionAsync(permissionKey, role, productId, organization);

    [Given("permission {string} is attached to role {string} in {string} of {string}")]
    public async Task GivenAPermissionIsAttached(
        string permissionKey, string role, string productId, string organization)
    {
        await AttachPermissionAsync(permissionKey, role, productId, organization);
        EnsurePrecondition($"attaching '{permissionKey}' to role '{role}'");
    }

    [When("permission {string} is removed from role {string} in {string} of {string}")]
    public async Task WhenAPermissionIsRemoved(
        string permissionKey, string role, string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Delete,
            $"/roles/{_state.Resolve(role)}/permissions/{permissionKey}",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)));

    [When("the permission catalog of {string} in {string} is listed")]
    public async Task WhenThePermissionCatalogIsListed(string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Get,
            "/permissions",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)));

    // ---- assignments ----------------------------------------------------------------------------------

    [When("role {string} is assigned to group {string} in {string} of {string}")]
    public Task WhenARoleIsAssigned(string role, string group, string productId, string organization)
        => AssignRoleAsync(role, group, productId, organization, label: null);

    [When("role {string} is assigned to group {string} in {string} of {string} as {string}")]
    public Task WhenARoleIsAssignedAs(
        string role, string group, string productId, string organization, string label)
        => AssignRoleAsync(role, group, productId, organization, label);

    [Given("role {string} is assigned to group {string} in {string} of {string}")]
    public async Task GivenARoleIsAssigned(string role, string group, string productId, string organization)
    {
        await AssignRoleAsync(role, group, productId, organization, label: null);
        EnsurePrecondition($"assigning role '{role}' to group '{group}'");
    }

    [Given("role {string} is assigned to group {string} in {string} of {string} as {string}")]
    public async Task GivenARoleIsAssignedAs(
        string role, string group, string productId, string organization, string label)
    {
        await AssignRoleAsync(role, group, productId, organization, label);
        EnsurePrecondition($"assigning role '{role}' to group '{group}' as {label}");
    }

    [When("role {string} is unassigned from group {string} in {string} of {string}")]
    public async Task WhenARoleIsUnassigned(string role, string group, string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Delete,
            $"/groups/{_state.Resolve(group)}/roles/{_state.Resolve(role)}",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)));

    // ---- scope --------------------------------------------------------------------------------------

    [When("the scope of assignment {string} is set to {string} {string} in {string}")]
    public Task WhenTheScopeIsSet(string assignment, string kind, string value, string organization)
        => ConfigureScopeAsync(assignment, [Row(kind, Value(value))], "hr", organization);

    [Given("the scope of assignment {string} is {string} {string} in {string}")]
    public async Task GivenTheScopeIs(string assignment, string kind, string value, string organization)
    {
        await ConfigureScopeAsync(assignment, [Row(kind, Value(value))], "hr", organization);
        EnsurePrecondition($"configuring scope {kind} '{value}' on assignment '{assignment}'");
    }

    /// <summary>
    /// The same write with the product named explicitly, for the scenarios that deliberately
    /// point scope at a product which evaluates none.
    /// </summary>
    [When("the scope of assignment {string} is set to {string} {string} in {string} of {string}")]
    public Task WhenTheScopeIsSetInAProduct(
        string assignment, string kind, string value, string productId, string organization)
        => ConfigureScopeAsync(assignment, [Row(kind, Value(value))], productId, organization);

    /// <summary>
    /// Several rows at once. The API replaces the whole set, so this is how a scenario expresses
    /// a reach made of more than one row — two units, or a unit plus one named person.
    /// </summary>
    [When("the scope of assignment {string} in {string} is set to:")]
    public Task WhenTheScopeIsSetFromATable(string assignment, string organization, DataTable table)
        => ConfigureScopeAsync(assignment, RowsOf(table), "hr", organization);

    [Given("the scope of assignment {string} in {string} is:")]
    public async Task GivenTheScopeIsFromATable(string assignment, string organization, DataTable table)
    {
        await ConfigureScopeAsync(assignment, RowsOf(table), "hr", organization);
        EnsurePrecondition($"configuring {table.Rows.Count} scope row(s) on assignment '{assignment}'");
    }

    [When("the scope of assignment {string} in {string} of {string} is set to:")]
    public Task WhenTheScopeIsSetFromATableInAProduct(string assignment, string productId, string organization, DataTable table)
        => ConfigureScopeAsync(assignment, RowsOf(table), productId, organization);

    [Given("the scope of assignment {string} in {string} of {string} is:")]
    public async Task GivenTheScopeIsFromATableInAProduct(string assignment, string productId, string organization, DataTable table)
    {
        await ConfigureScopeAsync(assignment, RowsOf(table), productId, organization);
        EnsurePrecondition($"configuring {table.Rows.Count} scope row(s) on assignment '{assignment}' in {productId}");
    }

    [Given("the scope of assignment {string} is {string} {string} in {string} of {string}")]
    public async Task GivenTheScopeIsInAProduct(string assignment, string kind, string value, string productId, string organization)
    {
        await ConfigureScopeAsync(assignment, [Row(kind, Value(value))], productId, organization);
        EnsurePrecondition($"configuring scope {kind} '{value}' on assignment '{assignment}' in {productId}");
    }

    [When("the scope of assignment {string} in {string} of {string} is removed")]
    public async Task WhenTheScopeIsRemovedInAProduct(string assignment, string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Delete,
            $"/scopes/{_state.Resolve(assignment)}",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)));

    [When("the scope of assignment {string} in {string} is removed")]
    public async Task WhenTheScopeIsRemoved(string assignment, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Delete,
            $"/scopes/{_state.Resolve(assignment)}",
            _state.Token,
            NebiClient.Context("hr", _state.Resolve(organization)));

    [When("the scope of assignment {string} in {string} is read")]
    public async Task WhenTheScopeIsRead(string assignment, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Get,
            $"/scopes/{_state.Resolve(assignment)}",
            _state.Token,
            NebiClient.Context("hr", _state.Resolve(organization)));

    [When("the scope of assignment {string} in {string} of {string} is read")]
    public async Task WhenTheScopeIsReadInAProduct(string assignment, string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Get,
            $"/scopes/{_state.Resolve(assignment)}",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)));

    // ---- routes that deliberately do not exist ---------------------------------------------------

    /// <summary>
    /// Asks for a user-to-role route.
    /// </summary>
    /// <remarks>
    /// The model has no such relationship, so the point of these three steps is that the request
    /// finds no route at all. Asserting the 404 is what makes "direct assignment is unsupported"
    /// an executable claim rather than a sentence in a document.
    /// </remarks>
    [When("a role is assigned directly to user {string} in {string} of {string}")]
    public async Task WhenARoleIsAssignedDirectlyToAUser(string userId, string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Put,
            $"/users/{_state.Resolve(userId)}/roles/{_state.Resolve("the role")}",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)));

    [When("a permission is attached directly to user {string} in {string} of {string}")]
    public async Task WhenAPermissionIsAttachedDirectlyToAUser(
        string userId, string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Put,
            $"/users/{_state.Resolve(userId)}/permissions/crm.customer.read",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)));

    [When("a permission is attached directly to group {string} in {string} of {string}")]
    public async Task WhenAPermissionIsAttachedDirectlyToAGroup(
        string group, string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Put,
            $"/groups/{_state.Resolve(group)}/permissions/crm.customer.read",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)));

    // ---- reads --------------------------------------------------------------------------------------

    [When("the effective access of {string} in {string} of {string} is read")]
    public async Task WhenEffectiveAccessIsRead(string userId, string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Get,
            $"/users/{_state.Resolve(userId)}/access",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)));

    [When("the users of {string} in {string} are listed")]
    public async Task WhenTheUsersAreListed(string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Get,
            "/users",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)));

    [When("the organizations the actor administers are listed")]
    public async Task WhenAdministeredOrganizationsAreListed()
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Get, "/organizations", _state.Token);

    [When("the product catalog of {string} is listed")]
    public async Task WhenTheProductCatalogIsListed(string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Get, "/products", _state.Token, $"organizationId={_state.Resolve(organization)}");

    [When("the audit of {string} in {string} is read")]
    public async Task WhenTheAuditIsRead(string productId, string organization)
        => _state.LastResponse = productId == "access"
            // The access product has no product surface: it is platform-managed, and its history is
            // read through the platform audit, filtered to the organization and product asked about.
            ? await _state.Client.PlatformAsync(
                HttpMethod.Get,
                $"/audit?organizationId={Uri.EscapeDataString(_state.Resolve(organization))}&productId=access&take=50",
                _state.Token)
            : await _state.Client.AccessAsync(
                HttpMethod.Get,
                "/audit",
                _state.Token,
                NebiClient.Context(productId, _state.Resolve(organization), "take=50"));

    /// <summary>
    /// Checks the role just read against the product's own permission catalog.
    /// </summary>
    /// <remarks>
    /// The catalog is the set of keys the product actually checks. A role carrying anything else
    /// would be granting something no gateway will ever ask about — or, worse, a key belonging to
    /// another product.
    /// </remarks>
    [Then("every permission of the role is in the catalog of {string} in {string}")]
    public async Task ThenEveryRolePermissionIsInTheCatalog(string productId, string organization)
    {
        var carried = _state.LastResponse!.Json
            .GetProperty("permissionKeys")
            .EnumerateArray()
            .Select(entry => entry.GetString()!)
            .ToArray();

        var catalogResponse = await _state.Client.AccessAsync(
            HttpMethod.Get,
            "/permissions",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)));

        Assert.True(catalogResponse.IsSuccess, $"Could not read the catalog. {catalogResponse.Describe()}");

        var catalog = catalogResponse.Json
            .EnumerateArray()
            .Select(entry => entry.GetProperty("permissionKey").GetString()!)
            .ToArray();

        foreach (var key in carried)
        {
            Assert.True(
                catalog.Contains(key, StringComparer.OrdinalIgnoreCase),
                $"The role carries '{key}', which is not in the catalog of {productId}: " +
                string.Join(", ", catalog));
        }

        Assert.True(carried.Length > 0, "The role carries no permissions, so this proves nothing.");
    }

    // ---- plumbing -------------------------------------------------------------------------------------

    private async Task CreateGroupAsync(string name, string productId, string organization, string? label)
    {
        var groupId = $"grp-{_state.Nonce}-{_state.NextSequence()}-{Slug(name)}";

        _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Post,
            "/groups",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)),
            new { name, groupId });

        if (!_state.LastResponse.IsSuccess)
        {
            return;
        }

        _state.Remember("the group", groupId);
        _state.Remember($"the group {name}", groupId);

        if (label is not null)
        {
            _state.Remember(label, groupId);
        }
    }

    private async Task CreateRoleAsync(
        string name, string productId, string organization, string? permissionKeys, string? label)
    {
        var roleId = $"role-{_state.Nonce}-{_state.NextSequence()}-{Slug(name)}";

        object body = permissionKeys is null
            ? new { name, roleId }
            : new { name, roleId, permissionKeys = PlatformSteps.Split(permissionKeys) };

        _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Post,
            "/roles",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)),
            body);

        if (!_state.LastResponse.IsSuccess)
        {
            return;
        }

        _state.Remember("the role", roleId);
        _state.Remember($"the role {name}", roleId);

        if (label is not null)
        {
            _state.Remember(label, roleId);
        }
    }

    private async Task AddMemberAsync(string userId, string group, string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Put,
            $"/groups/{_state.Resolve(group)}/members/{_state.Resolve(userId)}",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)));

    private async Task AttachPermissionAsync(
        string permissionKey, string role, string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Put,
            $"/roles/{_state.Resolve(role)}/permissions/{permissionKey}",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)));

    private async Task AssignRoleAsync(
        string role, string group, string productId, string organization, string? label)
    {
        var roleId = _state.Resolve(role);
        var assignmentId = $"assignment-{_state.Nonce}-{Slug(label ?? roleId)}-{_state.NextSequence()}";

        _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Put,
            $"/groups/{_state.Resolve(group)}/roles/{roleId}",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization), $"assignmentId={assignmentId}"));

        if (!_state.LastResponse.IsSuccess)
        {
            return;
        }

        _state.Remember("the assignment", assignmentId);
        _state.Remember("the assignment", assignmentId);

        if (label is not null)
        {
            _state.Remember(label, assignmentId);
        }
    }

    private async Task ConfigureScopeAsync(
        string assignment, IReadOnlyList<object> rows, string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Put,
            $"/scopes/{_state.Resolve(assignment)}",
            _state.Token,
            NebiClient.Context(productId, _state.Resolve(organization)),
            new { scopes = rows });

    /// <summary>
    /// One scope row, as the API receives it.
    /// </summary>
    /// <remarks>
    /// The value rules distinguish three things a scenario needs to be able to say, so the
    /// Gherkin says them explicitly rather than relying on how a blank cell is read:
    /// <list type="bullet">
    /// <item>an empty cell, or <c>-</c>: the value is <b>omitted</b> from the request;</item>
    /// <item><c>(empty)</c>: an empty string is sent;</item>
    /// <item><c>(blank)</c>: a whitespace-only string is sent;</item>
    /// <item>anything else: sent exactly as written, untrimmed.</item>
    /// </list>
    /// </remarks>
    private static object Row(string kind, string? value) => value?.Trim() switch
    {
        null or "" or "-" => new { kind },
        "(empty)" => new { kind, value = string.Empty },
        "(blank)" => new { kind, value = "   " },
        _ => new { kind, value }
    };

    /// <summary>A scope value that may be a label a previous step remembered, such as a brand the scenario created.</summary>
    private string? Value(string? value)
        => value is not null && (value.StartsWith('$') || value.StartsWith("the ", StringComparison.OrdinalIgnoreCase))
            ? _state.Resolve(value)
            : value;

    private IReadOnlyList<object> RowsOf(DataTable table)
        => [.. table.Rows.Select(row => Row(
            row["Kind"],
            Value(table.Header.Contains("Value") ? row["Value"] : null)))];

    /// <summary>
    /// Fails the scenario when a <c>Given</c> did not actually build the world it describes.
    /// </summary>
    private void EnsurePrecondition(string what)
    {
        var response = _state.LastResponse!;

        if (!response.IsSuccess)
        {
            throw new InvalidOperationException(
                $"Precondition failed while {what}. The scenario cannot prove anything from here. " +
                response.Describe());
        }
    }

    private static string Slug(string name)
        => new(name.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
}
