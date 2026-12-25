using System.Text.Json;
using Nebi.Business.IntegrationTests.Fixtures;
using Reqnroll;

namespace Nebi.Business.IntegrationTests.StepDefinitions;

/// <summary>
/// What the administrative API answered.
/// </summary>
/// <remarks>
/// Shared by every feature, so a scenario asserts an outcome in the same words whether it was
/// creating a role or being refused one. Each failure message carries the actual body, because
/// "expected 204, got 403" on its own sends the reader back to the logs.
/// </remarks>
[Binding]
public sealed class OutcomeSteps
{
    private readonly ScenarioState _state;

    public OutcomeSteps(ScenarioState state) => _state = state;

    // ---- status --------------------------------------------------------------------------------

    [Then("the request succeeds")]
    public void ThenTheRequestSucceeds()
        => Assert.True(Response().IsSuccess, $"Expected the request to succeed. {Response().Describe()}");

    [Then("the request is refused with HTTP {int}")]
    [Then("the request answers HTTP {int}")]
    public void ThenTheRequestAnswers(int status)
        => Assert.True(
            Response().StatusCode == status,
            $"Expected HTTP {status}. {Response().Describe()}");

    [Then("the error code is {string}")]
    public void ThenTheErrorCodeIs(string errorCode)
        => Assert.True(
            string.Equals(Response().ErrorCode, errorCode, StringComparison.Ordinal),
            $"Expected errorCode '{errorCode}', got '{Response().ErrorCode}'. {Response().Describe()}");

    [Then("the message mentions {string}")]
    public void ThenTheMessageMentions(string fragment)
    {
        // Title and detail both carry prose a reader acts on — which of the two holds the
        // specific part varies by endpoint — so the whole body is what gets searched.
        Assert.True(
            Response().Body.Contains(fragment, StringComparison.OrdinalIgnoreCase),
            $"Expected the message to mention '{fragment}'. {Response().Describe()}");
    }

    // ---- roles ----------------------------------------------------------------------------------

    [Then("the role carries permissions {string}")]
    public void ThenTheRoleCarriesPermissions(string permissionKeys)
    {
        var expected = PlatformSteps.Split(permissionKeys).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        var actual = Strings("permissionKeys").OrderBy(k => k, StringComparer.Ordinal).ToArray();

        Assert.True(
            expected.SequenceEqual(actual, StringComparer.OrdinalIgnoreCase),
            $"Expected the role to carry [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}].");
    }

    [Then("the role carries no permissions")]
    public void ThenTheRoleCarriesNoPermissions()
    {
        var actual = Strings("permissionKeys");

        Assert.True(actual.Length == 0, $"Expected no permissions, got [{string.Join(", ", actual)}].");
    }

    [Then("the role is named {string}")]
    public void ThenTheRoleIsNamed(string name)
    {
        var actual = Response().Json.GetProperty("name").GetString();

        Assert.True(
            string.Equals(actual, name, StringComparison.Ordinal),
            $"Expected the role to be named '{name}', got '{actual}'.");
    }

    [Then("the group is named {string}")]
    public void ThenTheGroupIsNamed(string name)
    {
        var actual = Response().Json.GetProperty("name").GetString();

        Assert.True(
            string.Equals(actual, name, StringComparison.Ordinal),
            $"Expected the group to be named '{name}', got '{actual}'.");
    }

    [Then("the role is a {string} role")]
    public void ThenTheRoleIsOfType(string roleType)
    {
        var actual = Response().Json.GetProperty("roleType").GetString();

        Assert.True(
            string.Equals(actual, roleType, StringComparison.OrdinalIgnoreCase),
            $"Expected a {roleType} role, got {actual}.");
    }

    [Then("the role belongs to organization {string}")]
    public void ThenTheRoleBelongsTo(string organization)
    {
        var expected = _state.Resolve(organization);
        var actual = Response().Json.GetProperty("organizationId").GetString();

        Assert.True(
            string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase),
            $"Expected the role to belong to '{expected}', got '{actual}'.");
    }

    [Then("the role was provisioned from template {string}")]
    public void ThenTheRoleCameFromTemplate(string templateRoleId)
    {
        var actual = Response().Json.GetProperty("templateRoleId").GetString();

        Assert.True(
            string.Equals(actual, templateRoleId, StringComparison.OrdinalIgnoreCase),
            $"Expected the role to come from template '{templateRoleId}', got '{actual}'.");
    }

    // ---- lists ------------------------------------------------------------------------------------

    [Then("the listed roles include {string}")]
    public void ThenTheListedRolesInclude(string roleId)
        => AssertListContains("roleId", _state.Resolve(roleId), expected: true, "roles");

    [Then("the listed roles do not include {string}")]
    public void ThenTheListedRolesDoNotInclude(string roleId)
        => AssertListContains("roleId", _state.Resolve(roleId), expected: false, "roles");

    [Then("every listed role belongs to organization {string}")]
    public void ThenEveryListedRoleBelongsTo(string organization)
    {
        var expected = _state.Resolve(organization);

        foreach (var role in Response().Json.EnumerateArray())
        {
            var owner = role.GetProperty("organizationId").GetString();

            Assert.True(
                string.Equals(owner, expected, StringComparison.OrdinalIgnoreCase),
                $"Role '{role.GetProperty("roleId").GetString()}' belongs to '{owner}', not '{expected}'. " +
                "A role list must never cross the organization boundary.");
        }
    }

    [Then("a Default role provisioned from template {string} is listed")]
    public void ThenADefaultRoleFromTemplateIsListed(string templateRoleId)
    {
        var match = Response().Json.EnumerateArray().FirstOrDefault(role =>
            role.TryGetProperty("templateRoleId", out var template) &&
            string.Equals(template.GetString(), templateRoleId, StringComparison.OrdinalIgnoreCase));

        Assert.True(
            match.ValueKind != JsonValueKind.Undefined,
            $"No role provisioned from '{templateRoleId}' was listed. Listed: {DescribeList("roleId")}.");

        Assert.True(
            string.Equals(match.GetProperty("roleType").GetString(), "Default", StringComparison.OrdinalIgnoreCase),
            "A role provisioned from a template must be reported as a Default role.");

        _state.Remember($"the provisioned {templateRoleId}", match.GetProperty("roleId").GetString()!);
    }

    [Then("exactly {int} Default roles are listed")]
    public void ThenExactlyNDefaultRolesAreListed(int count)
    {
        var actual = Response().Json
            .EnumerateArray()
            .Count(role => string.Equals(
                role.GetProperty("roleType").GetString(), "Default", StringComparison.OrdinalIgnoreCase));

        Assert.True(
            actual == count,
            $"Expected {count} Default roles — provisioning must not duplicate them — got {actual}. " +
            $"Listed: {DescribeList("roleId")}.");
    }

    /// <summary>
    /// No group in the list carries this display name.
    /// </summary>
    /// <remarks>
    /// For the scenarios where a creation was refused: there is no identifier to look for,
    /// because nothing was created, so the name is what the assertion has to go on.
    /// </remarks>
    [Then("no listed group is named {string}")]
    public void ThenNoListedGroupIsNamed(string name)
    {
        var names = Response().Json
            .EnumerateArray()
            .Select(entry => entry.GetProperty("name").GetString()!)
            .ToArray();

        Assert.False(
            names.Contains(name, StringComparer.OrdinalIgnoreCase),
            $"Expected no group named '{name}', but the list holds: {string.Join(", ", names)}.");
    }

    [Then("exactly {int} groups are listed")]
    public void ThenExactlyNGroupsAreListed(int count)
    {
        var ids = Response().Json
            .EnumerateArray()
            .Select(entry => entry.GetProperty("groupId").GetString())
            .ToArray();

        Assert.True(ids.Length == count, $"Expected {count} group(s), got {ids.Length}: {string.Join(", ", ids)}.");
    }

    [Then("the listed groups include {string}")]
    public void ThenTheListedGroupsInclude(string groupId)
        => AssertListContains("groupId", _state.Resolve(groupId), expected: true, "groups");

    [Then("the listed groups do not include {string}")]
    public void ThenTheListedGroupsDoNotInclude(string groupId)
        => AssertListContains("groupId", _state.Resolve(groupId), expected: false, "groups");

    [Then("the listed members include {string}")]
    public void ThenTheListedMembersInclude(string userId)
        => AssertListContains("userId", _state.Resolve(userId), expected: true, "members");

    [Then("the listed members do not include {string}")]
    public void ThenTheListedMembersDoNotInclude(string userId)
        => AssertListContains("userId", _state.Resolve(userId), expected: false, "members");

    [Then("the listed users include {string}")]
    public void ThenTheListedUsersInclude(string userId)
        => AssertListContains("userId", _state.Resolve(userId), expected: true, "users");

    [Then("the listed permissions include {string}")]
    public void ThenTheListedPermissionsInclude(string permissionKey)
        => AssertListContains("permissionKey", permissionKey, expected: true, "permissions");

    [Then("the list is empty")]
    public void ThenTheListIsEmpty()
    {
        var count = Response().Json.EnumerateArray().Count();

        Assert.True(count == 0, $"Expected an empty list, got {count} entries.");
    }

    // ---- effective access ------------------------------------------------------------------------

    /// <summary>
    /// What the configuration grants, whatever the context currently says.
    /// </summary>
    /// <remarks>
    /// Switching an account, a membership, an organization or a product off deletes nothing. This
    /// is the list that proves it, and the list that says what will come back when the switch
    /// goes back on.
    /// </remarks>
    [Then("the configured permissions are {string}")]
    public void ThenTheConfiguredPermissionsAre(string permissionKeys)
        => AssertKeys("configuredPermissions", "configured", permissionKeys);

    [Then("the configured permissions include {string}")]
    public void ThenTheConfiguredPermissionsInclude(string permissionKey)
        => AssertIncludes("configuredPermissions", "configured", permissionKey);

    /// <summary>
    /// What is usable right now: configured, past every context gate, and with a reach where one
    /// is required.
    /// </summary>
    /// <remarks>
    /// A scope-bearing key here says a reach is configured for it, never that every employee or
    /// brand is within that reach. Only a decision answers that, and only per target.
    /// </remarks>
    [Then("the effective permissions are {string}")]
    public void ThenTheEffectivePermissionsAre(string permissionKeys)
        => AssertKeys("effectivePermissions", "effective", permissionKeys);

    [Then("the effective permissions include {string}")]
    public void ThenTheEffectivePermissionsInclude(string permissionKey)
        => AssertIncludes("effectivePermissions", "effective", permissionKey);

    [Then("no effective permissions are held")]
    public void ThenNoEffectivePermissionsAreHeld()
    {
        var effective = Strings("effectivePermissions");

        Assert.True(
            effective.Length == 0,
            $"Expected no effective permissions, got [{string.Join(", ", effective)}].");
    }

    [Then("no configured permissions are held")]
    public void ThenNoConfiguredPermissionsAreHeld()
    {
        var configured = Strings("configuredPermissions");

        Assert.True(
            configured.Length == 0,
            $"Expected no configured permissions, got [{string.Join(", ", configured)}].");
    }

    /// <summary>
    /// A key the configuration grants that cannot currently be used, and why.
    /// </summary>
    /// <remarks>
    /// The two lists say what; only this says why. The reason is an existing decision reason
    /// code, so an administrator reading it and a gateway operator reading a denial are reading
    /// the same vocabulary.
    /// </remarks>
    [Then("permission {string} is configured but not effective because {string}")]
    public void ThenAPermissionIsIneffective(string permissionKey, string reason)
    {
        var key = _state.Resolve(permissionKey);

        Assert.Contains(key, Strings("configuredPermissions"), StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain(key, Strings("effectivePermissions"), StringComparer.OrdinalIgnoreCase);

        var entries = Response().Json.GetProperty("ineffectivePermissions").EnumerateArray()
            .Select(entry => (
                Key: entry.GetProperty("permissionKey").GetString()!,
                Reason: entry.GetProperty("reason").GetString()!))
            .ToArray();

        var match = entries.FirstOrDefault(entry =>
            string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase));

        Assert.True(
            match.Key is not null,
            $"Expected '{key}' among the ineffective permissions " +
            $"[{string.Join(", ", entries.Select(entry => entry.Key))}].");

        Assert.True(
            string.Equals(match.Reason, reason, StringComparison.Ordinal),
            $"Expected '{key}' to be ineffective because '{reason}', got '{match.Reason}'.");
    }

    /// <summary>
    /// The invariant the whole distinction rests on.
    /// </summary>
    /// <remarks>
    /// Effective is built by filtering configured, so it can never contain a key configured does
    /// not. Asserted directly rather than inferred, because a response that broke it would
    /// otherwise look plausible.
    /// </remarks>
    [Then("the effective permissions are a subset of the configured permissions")]
    public void ThenEffectiveIsASubsetOfConfigured()
    {
        var configured = Strings("configuredPermissions");
        var effective = Strings("effectivePermissions");

        var stray = effective.Except(configured, StringComparer.OrdinalIgnoreCase).ToArray();

        Assert.True(
            stray.Length == 0,
            $"Effective permissions [{string.Join(", ", stray)}] are not configured.");
    }

    /// <summary>
    /// No permissions at all: neither configured nor effective.
    /// </summary>
    /// <remarks>
    /// Distinct from "nothing is held" on purpose. A user in a group whose role carries no
    /// permissions genuinely holds an assignment — the read reports it, and that is correct — but
    /// the assignment confers nothing.
    /// </remarks>
    [Then("no permissions are held")]
    public void ThenNoPermissionsAreHeld()
    {
        var configured = Strings("configuredPermissions");
        var effective = Strings("effectivePermissions");

        Assert.True(
            configured.Length == 0 && effective.Length == 0,
            $"Expected the user to hold no permissions, got configured " +
            $"[{string.Join(", ", configured)}] and effective [{string.Join(", ", effective)}].");
    }

    /// <summary>
    /// The overall context, in the same vocabulary a decision uses.
    /// </summary>
    /// <remarks>
    /// <c>allowed</c> when every context condition holds, otherwise the first that failed. It
    /// describes the context and never the configuration: a user whose membership is switched off
    /// still has whatever was configured for them, which is what the configured list reports.
    /// </remarks>
    [Then("the effective access reason is {string}")]
    public void ThenTheEffectiveAccessReasonIs(string reason)
    {
        var actual = Response().Json.GetProperty("reason").GetString();

        Assert.True(
            string.Equals(actual, reason, StringComparison.Ordinal),
            $"Expected the effective-access reason '{reason}', got '{actual}'.");
    }

    // ---- the context the summary reports ---------------------------------------------------------

    [Then("the reported user status is {string}")]
    public void ThenTheReportedUserStatusIs(string status) => AssertContext("userStatus", status);

    [Then("the reported membership status is {string}")]
    public void ThenTheReportedMembershipStatusIs(string status) => AssertContext("membershipStatus", status);

    [Then("the reported organization status is {string}")]
    public void ThenTheReportedOrganizationStatusIs(string status) => AssertContext("organizationStatus", status);

    [Then("the reported product status is {string}")]
    public void ThenTheReportedProductStatusIs(string status) => AssertContext("productStatus", status);

    [Then("the product is reported as enabled")]
    public void ThenTheProductIsReportedEnabled() => AssertProductEnabled(true);

    [Then("the product is reported as not enabled")]
    public void ThenTheProductIsReportedNotEnabled() => AssertProductEnabled(false);

    private void AssertProductEnabled(bool expected)
    {
        var actual = Response().Json.GetProperty("isProductEnabled").GetBoolean();

        Assert.True(actual == expected, $"Expected isProductEnabled {expected}, got {actual}.");
    }

    private void AssertContext(string property, string expected)
    {
        var element = Response().Json.GetProperty(property);
        var actual = element.ValueKind == System.Text.Json.JsonValueKind.Null ? "none" : element.GetString();

        Assert.True(
            string.Equals(actual, expected, StringComparison.Ordinal),
            $"Expected {property} '{expected}', got '{actual}'.");
    }

    private void AssertKeys(string property, string label, string permissionKeys)
    {
        var expected = PlatformSteps.Split(permissionKeys).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        var actual = Strings(property).OrderBy(k => k, StringComparer.Ordinal).ToArray();

        Assert.True(
            expected.SequenceEqual(actual, StringComparer.OrdinalIgnoreCase),
            $"Expected {label} permissions [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}].");
    }

    private void AssertIncludes(string property, string label, string permissionKey)
    {
        var actual = Strings(property);

        Assert.True(
            actual.Contains(permissionKey, StringComparer.OrdinalIgnoreCase),
            $"Expected '{permissionKey}' among the {label} permissions [{string.Join(", ", actual)}].");
    }

    [Then("the effective access reports {int} assignment")]
    [Then("the effective access reports {int} assignments")]
    public void ThenTheEffectiveAccessReportsGrants(int count)
    {
        var actual = Response().Json.GetProperty("assignments").EnumerateArray().Count();

        Assert.True(actual == count, $"Expected {count} assignment(s) in the effective-access read, got {actual}.");
    }

    [Then("nothing is held")]
    public void ThenNothingIsHeld()
    {
        var permissions = Strings("configuredPermissions");
        var assignments = Response().Json.GetProperty("assignments").EnumerateArray().Count();

        Assert.True(
            permissions.Length == 0 && assignments == 0,
            $"Expected the user to hold nothing, got permissions [{string.Join(", ", permissions)}] " +
            $"through {assignments} assignment(s).");
    }

    // ---- scope -----------------------------------------------------------------------------------

    [Then("the assignment reaches {string} {string}")]
    public void ThenTheAssignmentReaches(string kind, string value)
    {
        var rows = Response().Json
            .GetProperty("scopes")
            .EnumerateArray()
            .Select(row => row.GetProperty("kind").GetString() + ":" + (row.TryGetProperty("value", out var v) ? v.GetString() : null))
            .ToArray();

        var expected = string.IsNullOrWhiteSpace(value) || value == "-" ? kind + ":" : kind + ":" + _state.Resolve(value);

        Assert.True(
            rows.Contains(expected, StringComparer.OrdinalIgnoreCase),
            $"Expected the assignment to reach '{expected}', got [{string.Join(", ", rows)}].");
    }

    [Then("the assignment reaches nothing")]
    public void ThenTheAssignmentReachesNothing()
    {
        var count = Response().Json.GetProperty("scopes").EnumerateArray().Count();

        Assert.True(count == 0, $"Expected the assignment to have no scope rows, got {count}.");
    }

    [Then("the assignment has exactly {int} scope row")]
    [Then("the assignment has exactly {int} scope rows")]
    public void ThenTheAssignmentHasScopeRows(int count)
    {
        var actual = Response().Json.GetProperty("scopes").EnumerateArray().Count();

        Assert.True(
            actual == count,
            $"Expected {count} scope row(s) — configuring scope replaces rather than appends — got {actual}.");
    }

    // ---- groups ------------------------------------------------------------------------------------

    [Then("the group has members {string}")]
    public void ThenTheGroupHasMembers(string userIds)
    {
        var expected = PlatformSteps.Split(userIds)
            .Select(_state.Resolve)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();

        var actual = Strings("memberUserIds").OrderBy(id => id, StringComparer.Ordinal).ToArray();

        Assert.True(
            expected.SequenceEqual(actual, StringComparer.OrdinalIgnoreCase),
            $"Expected the group to hold exactly [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}].");
    }

    [Then("the group has no members")]
    public void ThenTheGroupHasNoMembers()
    {
        var actual = Strings("memberUserIds");

        Assert.True(actual.Length == 0, $"Expected no members, got [{string.Join(", ", actual)}].");
    }

    [Then("the group holds roles {string}")]
    public void ThenTheGroupHoldsRoles(string roleIds)
    {
        var expected = PlatformSteps.Split(roleIds)
            .Select(_state.Resolve)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();

        var actual = Strings("roleIds").OrderBy(id => id, StringComparer.Ordinal).ToArray();

        Assert.True(
            expected.SequenceEqual(actual, StringComparer.OrdinalIgnoreCase),
            $"Expected the group to hold exactly roles [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}].");
    }

    [Then("the group holds no roles")]
    public void ThenTheGroupHoldsNoRoles()
    {
        var actual = Strings("roleIds");

        Assert.True(actual.Length == 0, $"Expected the group to hold no roles, got [{string.Join(", ", actual)}].");
    }

    // ---- permission catalog -------------------------------------------------------------------------

    [Then("the permission catalog contains {string} with dimension {string}")]
    public void ThenTheCatalogContains(string permissionKey, string dimension)
    {
        var match = Response().Json.EnumerateArray().FirstOrDefault(entry =>
            string.Equals(entry.GetProperty("permissionKey").GetString(), permissionKey, StringComparison.OrdinalIgnoreCase));

        Assert.True(
            match.ValueKind != JsonValueKind.Undefined,
            $"'{permissionKey}' is not in the catalog. Catalog: {DescribeList("permissionKey")}.");

        Assert.True(
            string.Equals(match.GetProperty("targetDimension").GetString(), dimension, StringComparison.OrdinalIgnoreCase),
            $"Expected '{permissionKey}' to declare dimension {dimension}, got " +
            $"{match.GetProperty("targetDimension").GetString()}.");
    }

    [Then("the permission catalog does not contain {string}")]
    public void ThenTheCatalogDoesNotContain(string permissionKey)
        => AssertListContains("permissionKey", permissionKey, expected: false, "permission catalog");

    [Then("every catalog entry belongs to product {string}")]
    public void ThenEveryCatalogEntryBelongsToProduct(string productId)
    {
        foreach (var entry in Response().Json.EnumerateArray())
        {
            var owner = entry.GetProperty("productId").GetString();

            Assert.True(
                string.Equals(owner, productId, StringComparison.OrdinalIgnoreCase),
                $"'{entry.GetProperty("permissionKey").GetString()}' belongs to product '{owner}', not '{productId}'.");
        }
    }

    // ---- scope tables ---------------------------------------------------------------------------------

    /// <summary>A scope value in a table may be a label a previous step remembered, such as a brand the scenario created.</summary>
    private string? ResolveScopeValue(string? value)
        => value is not null && (value.StartsWith('$') || value.StartsWith("the ", StringComparison.OrdinalIgnoreCase))
            ? _state.Resolve(value)
            : value;

    [Then("the assignment has exactly the scopes:")]
    public void ThenTheAssignmentHasExactlyTheScopes(DataTable table)
    {
        var expected = table.Rows
            .Select(row => Describe(row["Kind"], table.Header.Contains("Value") ? ResolveScopeValue(row["Value"]) : null))
            .OrderBy(row => row, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var actual = ScopeRows().OrderBy(row => row, StringComparer.OrdinalIgnoreCase).ToArray();

        Assert.True(
            expected.SequenceEqual(actual, StringComparer.OrdinalIgnoreCase),
            $"Expected the assignment to reach exactly [{string.Join(", ", expected)}], " +
            $"got [{string.Join(", ", actual)}]. Configuring scope replaces the whole set.");
    }

    // ---- audit -------------------------------------------------------------------------------------

    /// <summary>
    /// Asserts that <b>one</b> audit record matches every named property.
    /// </summary>
    /// <remarks>
    /// Matching each property against the whole list separately would pass when the action came
    /// from one record and the actor from another — which is exactly the kind of agreement an
    /// audit trail is supposed to prove.
    /// </remarks>
    [Then("the audit contains one record where:")]
    public void ThenTheAuditContainsOneRecordWhere(DataTable table)
    {
        var expected = table.Rows.ToDictionary(
            row => row["Property"],
            row => _state.Resolve(row["Value"]),
            StringComparer.OrdinalIgnoreCase);

        var records = Response().Json.EnumerateArray().ToArray();

        var matches = records.Where(record => expected.All(pair =>
            record.TryGetProperty(pair.Key, out var value) &&
            string.Equals(value.ValueKind == JsonValueKind.Null ? null : value.GetString(), pair.Value, StringComparison.OrdinalIgnoreCase)))
            .ToArray();

        Assert.True(
            matches.Length > 0,
            $"No single audit record matched all of [{string.Join(", ", expected.Select(p => $"{p.Key}={p.Value}"))}]. " +
            $"Records seen: {string.Join(" | ", records.Select(Summarise))}");
    }

    [Then("the audit contains exactly {int} record with action {string}")]
    [Then("the audit contains exactly {int} records with action {string}")]
    public void ThenTheAuditContainsExactly(int count, string action)
    {
        var actual = Response().Json
            .EnumerateArray()
            .Count(record => string.Equals(
                record.GetProperty("action").GetString(), action, StringComparison.OrdinalIgnoreCase));

        Assert.True(
            actual == count,
            $"Expected exactly {count} '{action}' record(s), got {actual}. A change that did not happen " +
            "must not be audited as though it had.");
    }

    [Then("the audit contains no record with action {string}")]
    public void ThenTheAuditContainsNoRecordWithAction(string action)
    {
        var actions = Response().Json
            .EnumerateArray()
            .Select(record => record.GetProperty("action").GetString())
            .ToArray();

        Assert.False(
            actions.Contains(action, StringComparer.OrdinalIgnoreCase),
            $"Expected no '{action}' record, but the audit holds: {string.Join(", ", actions)}.");
    }

    // ---- legacy audit assertions ---------------------------------------------------------------------


    [Then("the audit records an action {string} by {string}")]
    public void ThenTheAuditRecords(string action, string actorId)
    {
        var expectedActor = _state.Resolve(actorId);

        var match = Response().Json.EnumerateArray().FirstOrDefault(record =>
            string.Equals(record.GetProperty("action").GetString(), action, StringComparison.OrdinalIgnoreCase));

        Assert.True(
            match.ValueKind != JsonValueKind.Undefined,
            $"No audit record with action '{action}'. Actions seen: " +
            string.Join(", ", Response().Json.EnumerateArray().Select(r => r.GetProperty("action").GetString())));

        var actualActor = match.GetProperty("actorId").GetString();

        Assert.True(
            string.Equals(actualActor, expectedActor, StringComparison.OrdinalIgnoreCase),
            $"Expected '{action}' to be recorded against '{expectedActor}', got '{actualActor}'. " +
            "The actor comes from the token, never from the request.");
    }

    [Then("the audit targets organization {string}")]
    public void ThenTheAuditTargetsOrganization(string organization)
    {
        var expected = _state.Resolve(organization);

        var organizations = Response().Json
            .EnumerateArray()
            .Select(record => record.GetProperty("organizationId").GetString())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        Assert.True(
            organizations.Contains(expected, StringComparer.OrdinalIgnoreCase),
            $"Expected an audit record against '{expected}', got records for: {string.Join(", ", organizations)}.");
    }

    // ---- helpers ------------------------------------------------------------------------------------

    private Clients.NebiResponse Response()
        => _state.LastResponse
           ?? throw new InvalidOperationException("No request has been made yet in this scenario.");

    private string[] Strings(string property)
        => [.. Response().Json.GetProperty(property).EnumerateArray().Select(entry => entry.GetString()!)];

    private string DescribeList(string property)
        => string.Join(", ", Response().Json.EnumerateArray().Select(entry => entry.GetProperty(property).GetString()));

    private string[] ScopeRows()
        => [.. Response().Json
            .GetProperty("scopes")
            .EnumerateArray()
            .Select(row => Describe(
                row.GetProperty("kind").GetString(),
                row.TryGetProperty("value", out var value) && value.ValueKind == JsonValueKind.String
                    ? value.GetString()
                    : null))];

    private static string Describe(string? kind, string? value)
        => string.IsNullOrWhiteSpace(value) || value == "-" ? kind + ":" : kind + ":" + value;

    private static string Summarise(JsonElement record)
        => $"{Read(record, "action")} by {Read(record, "actorId")} on " +
           $"{Read(record, "entityType")}/{Read(record, "entityId")} " +
           $"in {Read(record, "organizationId")}/{Read(record, "productId")} " +
           $"[{Read(record, "previousValue")} -> {Read(record, "newValue")}]";

    private static string Read(JsonElement record, string property)
        => record.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!
            : "(none)";

    private void AssertListContains(string property, string value, bool expected, string what)
    {
        var values = Response().Json
            .EnumerateArray()
            .Select(entry => entry.GetProperty(property).GetString()!)
            .ToArray();

        var present = values.Contains(value, StringComparer.OrdinalIgnoreCase);

        Assert.True(
            present == expected,
            expected
                ? $"Expected '{value}' among the {what}, got: {(values.Length == 0 ? "(none)" : string.Join(", ", values))}."
                : $"Expected '{value}' NOT to be among the {what}, but it was: {string.Join(", ", values)}.");
    }
}
