using Nebi.Business.IntegrationTests.Fixtures;
using Reqnroll;

namespace Nebi.Business.IntegrationTests.StepDefinitions;

/// <summary>
/// The platform tier: organizations, their products, and who administers them.
/// </summary>
/// <remarks>
/// Every call here goes to <c>/api/platform</c> with whatever token the current actor holds. The
/// steps do not check who the actor is — that is the whole point. A scenario signs in as an
/// ordinary administrator, calls a platform operation, and asserts the refusal.
/// </remarks>
[Binding]
public sealed class PlatformSteps
{
    private readonly ScenarioState _state;

    public PlatformSteps(ScenarioState state) => _state = state;

    // ---- organizations --------------------------------------------------------------------------

    [When("an organization named {string} is created")]
    public async Task WhenAnOrganizationIsCreated(string name)
    {
        var organizationId = "org-" + _state.Nonce;

        _state.LastResponse = await _state.Client.PlatformAsync(
            HttpMethod.Post, "/organizations", _state.Token, new { name, organizationId });

        if (_state.LastResponse.IsSuccess)
        {
            _state.Remember("the organization", organizationId);
        }
    }

    [When("organization {string} is renamed to {string}")]
    public async Task WhenAnOrganizationIsRenamed(string organization, string name)
        => _state.LastResponse = await _state.Client.PlatformAsync(
            HttpMethod.Put, $"/organizations/{_state.Resolve(organization)}", _state.Token, new { name });

    [When("organization {string} is deactivated")]
    public async Task WhenAnOrganizationIsDeactivated(string organization)
        => _state.LastResponse = await _state.Client.PlatformAsync(
            HttpMethod.Put, $"/organizations/{_state.Resolve(organization)}/status", _state.Token, new { enabled = false });

    [When("organization {string} is activated")]
    public async Task WhenAnOrganizationIsActivated(string organization)
        => _state.LastResponse = await _state.Client.PlatformAsync(
            HttpMethod.Put, $"/organizations/{_state.Resolve(organization)}/status", _state.Token, new { enabled = true });

    [When("the organizations are listed")]
    public async Task WhenTheOrganizationsAreListed()
        => _state.LastResponse = await _state.Client.PlatformAsync(HttpMethod.Get, "/organizations", _state.Token);

    [When("organization {string} is read")]
    public async Task WhenAnOrganizationIsRead(string organization)
        => _state.LastResponse = await _state.Client.PlatformAsync(
            HttpMethod.Get, $"/organizations/{_state.Resolve(organization)}", _state.Token);

    // ---- products of an organization ---------------------------------------------------------------

    [Given("product {string} is enabled for organization {string}")]
    [When("product {string} is enabled for organization {string}")]
    public async Task WhenAProductIsEnabled(string productId, string organization)
    {
        _state.LastResponse = await _state.Client.PlatformAsync(
            HttpMethod.Put, $"/organizations/{_state.Resolve(organization)}/products/{productId}", _state.Token);
    }

    [When("product {string} is disabled for organization {string}")]
    public async Task WhenAProductIsDisabled(string productId, string organization)
        => _state.LastResponse = await _state.Client.PlatformAsync(
            HttpMethod.Delete, $"/organizations/{_state.Resolve(organization)}/products/{productId}", _state.Token);

    [When("the products of organization {string} are listed")]
    public async Task WhenTheProductsAreListed(string organization)
        => _state.LastResponse = await _state.Client.PlatformAsync(
            HttpMethod.Get, $"/organizations/{_state.Resolve(organization)}/products", _state.Token);

    // ---- organization administrators -----------------------------------------------------------------

    [Given("{string} is appointed administrator of organization {string}")]
    [When("{string} is appointed administrator of organization {string}")]
    public async Task WhenAnAdministratorIsAppointed(string userId, string organization)
        => _state.LastResponse = await _state.Client.PlatformAsync(
            HttpMethod.Put,
            $"/organizations/{_state.Resolve(organization)}/administrators/{_state.Resolve(userId)}",
            _state.Token);

    [When("the administrator role of {string} in organization {string} is revoked")]
    public async Task WhenAnAdministratorIsRevoked(string userId, string organization)
        => _state.LastResponse = await _state.Client.PlatformAsync(
            HttpMethod.Delete,
            $"/organizations/{_state.Resolve(organization)}/administrators/{_state.Resolve(userId)}",
            _state.Token);

    [When("the administrators of organization {string} are listed")]
    public async Task WhenTheAdministratorsAreListed(string organization)
        => _state.LastResponse = await _state.Client.PlatformAsync(
            HttpMethod.Get, $"/organizations/{_state.Resolve(organization)}/administrators", _state.Token);

    // ---- Default Role templates --------------------------------------------------------------------

    [When("the Default Role templates of product {string} are listed")]
    public async Task WhenTheTemplatesAreListed(string productId)
        => _state.LastResponse = await _state.Client.PlatformAsync(
            HttpMethod.Get, $"/role-templates?productId={productId}", _state.Token);

    [When("the Default Role template {string} is read")]
    public async Task WhenATemplateIsRead(string templateRoleId)
        => _state.LastResponse = await _state.Client.PlatformAsync(
            HttpMethod.Get, $"/role-templates/{templateRoleId}", _state.Token);

    [When("the Default Role template {string} is given permissions {string}")]
    public async Task WhenATemplateIsGivenPermissions(string templateRoleId, string permissionKeys)
        => _state.LastResponse = await _state.Client.PlatformAsync(
            HttpMethod.Put,
            $"/role-templates/{templateRoleId}/permissions",
            _state.Token,
            new { permissionKeys = Split(permissionKeys) });

    // ---- audit ---------------------------------------------------------------------------------------

    [When("the platform audit is read")]
    public async Task WhenThePlatformAuditIsRead()
        => _state.LastResponse = await _state.Client.PlatformAsync(HttpMethod.Get, "/audit?take=20", _state.Token);

    // ---- assertions specific to the platform surface -------------------------------------------------

    [Then("organization {string} has the products:")]
    public void ThenTheOrganizationHasProducts(string organization, DataTable table)
    {
        _ = organization;

        var byId = _state.LastResponse!.Json
            .EnumerateArray()
            .ToDictionary(p => p.GetProperty("productId").GetString()!, p => p, StringComparer.OrdinalIgnoreCase);

        foreach (var row in table.Rows)
        {
            var productId = row["product"];
            var expected = bool.Parse(row["available"]);

            Assert.True(byId.ContainsKey(productId), $"Product '{productId}' was not listed at all.");

            var actual = byId[productId].GetProperty("available").GetBoolean();

            Assert.True(
                actual == expected,
                $"Product '{productId}' in {organization}: expected available={expected}, got {actual} " +
                $"(organization status {byId[productId].GetProperty("status").GetString()}, " +
                $"global status {byId[productId].GetProperty("productStatus").GetString()}).");
        }
    }

    [Then("exactly {int} organizations are listed")]
    public void ThenExactlyNOrganizationsAreListed(int count)
    {
        var ids = _state.LastResponse!.Json
            .EnumerateArray()
            .Select(entry => entry.GetProperty("organizationId").GetString())
            .ToArray();

        Assert.True(
            ids.Length == count,
            $"Expected {count} organization(s), got {ids.Length}: {string.Join(", ", ids)}.");
    }

    [Then("the organization is {string}")]
    public void ThenTheOrganizationIs(string status)
    {
        var actual = _state.LastResponse!.Json.GetProperty("status").GetString();

        Assert.True(
            string.Equals(actual, status, StringComparison.OrdinalIgnoreCase),
            $"Expected the organization to be {status}, got {actual}.");
    }

    [Then("the organization list includes {string}")]
    public void ThenTheOrganizationListIncludes(string organization)
    {
        var ids = _state.LastResponse!.Json
            .EnumerateArray()
            .Select(entry => entry.GetProperty("organizationId").GetString())
            .ToArray();

        Assert.True(
            ids.Contains(_state.Resolve(organization), StringComparer.OrdinalIgnoreCase),
            $"Expected '{organization}' in the list, got: {string.Join(", ", ids)}.");
    }

    [Then("the administrators of the organization include {string}")]
    public void ThenTheAdministratorsInclude(string userId)
    {
        var ids = AdministratorIds();

        Assert.True(
            ids.Contains(_state.Resolve(userId), StringComparer.OrdinalIgnoreCase),
            $"Expected '{userId}' to be an administrator, got: {Describe(ids)}.");
    }

    [Then("the administrators of the organization do not include {string}")]
    public void ThenTheAdministratorsDoNotInclude(string userId)
    {
        var ids = AdministratorIds();

        Assert.False(
            ids.Contains(_state.Resolve(userId), StringComparer.OrdinalIgnoreCase),
            $"Expected '{userId}' not to be an administrator, but the list was: {Describe(ids)}.");
    }

    [Then("the template carries permissions {string}")]
    public void ThenTheTemplateCarriesPermissions(string permissionKeys)
    {
        var expected = Split(permissionKeys).OrderBy(key => key, StringComparer.Ordinal).ToArray();

        var actual = _state.LastResponse!.Json
            .GetProperty("permissionKeys")
            .EnumerateArray()
            .Select(entry => entry.GetString()!)
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToArray();

        Assert.True(
            expected.SequenceEqual(actual, StringComparer.OrdinalIgnoreCase),
            $"Expected the template to carry [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}].");
    }

    private string[] AdministratorIds()
    {
        var body = _state.LastResponse!.Json;

        // The list endpoint returns administrator objects; the organization endpoint returns a
        // flat array of identifiers. Both are legitimate ways to ask the question.
        return body.ValueKind == System.Text.Json.JsonValueKind.Array
            ? [.. body.EnumerateArray().Select(entry => entry.GetProperty("userId").GetString()!)]
            : [.. body.GetProperty("administratorUserIds").EnumerateArray().Select(entry => entry.GetString()!)];
    }

    private static string Describe(string[] ids) => ids.Length == 0 ? "(nobody)" : string.Join(", ", ids);

    internal static string[] Split(string commaSeparated)
        => [.. commaSeparated
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
}
