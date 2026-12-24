using System.Text.Json;
using Nebi.Business.IntegrationTests.Fixtures;
using Reqnroll;

namespace Nebi.Business.IntegrationTests.StepDefinitions;

/// <summary>
/// The administrative context read: what a client is told before it renders anything.
/// </summary>
/// <remarks>
/// These steps read the published JSON rather than any internal type, because that is what a
/// frontend will read. A field renamed without the client noticing is exactly the failure these
/// are here to catch.
/// </remarks>
[Binding]
public sealed class ContextSteps
{
    private readonly ScenarioState _state;

    public ContextSteps(ScenarioState state) => _state = state;

    // ---- reading it ------------------------------------------------------------------------------

    [When("the access management context is read")]
    public async Task WhenTheContextIsRead()
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Get, "/context", _state.Token);

    [When("the access management context of {string} is read")]
    public async Task WhenTheContextOfAnOrganizationIsRead(string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Get, "/context", _state.Token, $"organizationId={_state.Resolve(organization)}");

    // ---- who ---------------------------------------------------------------------------------------

    [Then("the context identifies {string}")]
    public void ThenTheContextIdentifies(string userId)
        => Assert.Equal(_state.Resolve(userId), Body().GetProperty("user").GetProperty("userId").GetString());

    [Then("the context names the user {string}")]
    public void ThenTheContextNamesTheUser(string displayName)
        => Assert.Equal(displayName, Body().GetProperty("user").GetProperty("displayName").GetString());

    [Then("the context reports platform administration")]
    public void ThenPlatformAdministration()
        => Assert.True(
            Body().GetProperty("administration").GetProperty("isPlatformAdmin").GetBoolean(),
            "Expected isPlatformAdmin to be true.");

    [Then("the context reports no platform administration")]
    public void ThenNoPlatformAdministration()
        => Assert.False(
            Body().GetProperty("administration").GetProperty("isPlatformAdmin").GetBoolean(),
            "Expected isPlatformAdmin to be false.");

    [Then("the context reports organization administration")]
    public void ThenOrganizationAdministration()
        => Assert.True(
            Body().GetProperty("administration").GetProperty("isOrganizationAdmin").GetBoolean(),
            "Expected isOrganizationAdmin to be true.");

    [Then("the context offers platform capabilities")]
    public void ThenPlatformCapabilities()
    {
        var capabilities = Body().GetProperty("platformCapabilities");

        Assert.NotEqual(JsonValueKind.Null, capabilities.ValueKind);

        foreach (var name in new[]
                 {
                     "canManageOrganizations",
                     "canManageOrganizationProducts",
                     "canManageOrganizationAdministrators"
                 })
        {
            Assert.True(capabilities.GetProperty(name).GetBoolean(), $"Expected {name} to be true.");
        }
    }

    [Then("the context offers no platform capabilities")]
    public void ThenNoPlatformCapabilities()
        => Assert.Equal(JsonValueKind.Null, Body().GetProperty("platformCapabilities").ValueKind);

    // ---- where -------------------------------------------------------------------------------------

    [Then("the context organization is {string}")]
    public void ThenTheContextOrganizationIs(string organization)
        => Assert.Equal(
            _state.Resolve(organization),
            Body().GetProperty("organization").GetProperty("organizationId").GetString());

    [Then("the context organization is named {string}")]
    public void ThenTheContextOrganizationIsNamed(string name)
        => Assert.Equal(name, Body().GetProperty("organization").GetProperty("name").GetString());

    [Then("the context has no organization")]
    public void ThenTheContextHasNoOrganization()
        => Assert.Equal(JsonValueKind.Null, Body().GetProperty("organization").ValueKind);

    // ---- which products -----------------------------------------------------------------------------

    [Then("the context lists exactly the products {string}")]
    public void ThenTheContextListsExactly(string productIds)
    {
        var expected = PlatformSteps.Split(productIds);

        Assert.Equal(expected, ProductIds());
    }

    [Then("the context lists no products")]
    public void ThenTheContextListsNoProducts()
        => Assert.Empty(ProductIds());

    [Then("the context lists product {string}")]
    public void ThenTheContextListsProduct(string productId)
        => Assert.Contains(productId, ProductIds());

    [Then("the context does not list product {string}")]
    public void ThenTheContextDoesNotListProduct(string productId)
        => Assert.DoesNotContain(productId, ProductIds());

    /// <summary>
    /// The order a client will render without sorting, so it has to be the order the server means.
    /// </summary>
    [Then("the listed products are in a deterministic order")]
    public void ThenProductsAreOrdered()
    {
        var actual = ProductIds();

        Assert.Equal(actual.OrderBy(id => id, StringComparer.Ordinal).ToArray(), actual);
        Assert.Equal(actual.Distinct(StringComparer.OrdinalIgnoreCase).Count(), actual.Length);
    }

    // ---- what each product is ------------------------------------------------------------------------

    [Then("product {string} has authorization mode {string}")]
    public void ThenTheAuthorizationModeIs(string productId, string mode)
        => Assert.Equal(mode, Product(productId).GetProperty("authorizationMode").GetString());

    [Then("product {string} supports scopes")]
    public void ThenTheProductSupportsScopes(string productId)
        => Assert.True(
            Product(productId).GetProperty("supportsScopes").GetBoolean(),
            $"Expected {productId} to support scopes.");

    [Then("product {string} does not support scopes")]
    public void ThenTheProductDoesNotSupportScopes(string productId)
        => Assert.False(
            Product(productId).GetProperty("supportsScopes").GetBoolean(),
            $"Expected {productId} not to support scopes.");

    [Then("product {string} supports exactly the scope kinds {string}")]
    public void ThenTheScopeKindsAre(string productId, string kinds)
    {
        var expected = PlatformSteps.Split(kinds).OrderBy(kind => kind, StringComparer.Ordinal).ToArray();
        var actual = Strings(Product(productId), "supportedScopeKinds");

        Assert.Equal(expected, actual);
    }

    [Then("product {string} offers no scope kinds")]
    public void ThenThereAreNoScopeKinds(string productId)
        => Assert.Empty(Strings(Product(productId), "supportedScopeKinds"));

    [Then("product {string} allows {string}")]
    public void ThenTheProductAllows(string productId, string capability)
        => AssertCapability(productId, capability, expected: true);

    [Then("product {string} does not allow {string}")]
    public void ThenTheProductDoesNotAllow(string productId, string capability)
        => AssertCapability(productId, capability, expected: false);

    [Then("product {string} allows every administrative action")]
    public void ThenEveryCapability(string productId)
    {
        var capabilities = Product(productId).GetProperty("capabilities");

        foreach (var property in capabilities.EnumerateObject())
        {
            Assert.True(property.Value.GetBoolean(), $"Expected {productId}.{property.Name} to be true.");
        }
    }

    private void AssertCapability(string productId, string capability, bool expected)
    {
        var capabilities = Product(productId).GetProperty("capabilities");

        Assert.True(
            capabilities.TryGetProperty(capability, out var value),
            $"No capability '{capability}' on product '{productId}'. Available: " +
            string.Join(", ", capabilities.EnumerateObject().Select(property => property.Name)));

        Assert.True(
            value.GetBoolean() == expected,
            $"Expected {productId}.{capability} to be {expected}, got {value.GetBoolean()}.");
    }

    // ---- reading the body -----------------------------------------------------------------------------

    private JsonElement Body()
    {
        Assert.True(
            _state.LastResponse!.IsSuccess,
            $"The context read did not succeed: {(int)_state.LastResponse.StatusCode} {_state.LastResponse.Body}");

        return _state.LastResponse.Json;
    }

    private JsonElement Product(string productId)
    {
        var match = Body().GetProperty("products").EnumerateArray()
            .Where(product => string.Equals(
                product.GetProperty("productId").GetString(), productId, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        Assert.True(
            match.Length == 1,
            $"Expected exactly one '{productId}' among [{string.Join(", ", ProductIds())}], found {match.Length}.");

        return match[0];
    }

    private string[] ProductIds()
        => [.. Body().GetProperty("products").EnumerateArray()
            .Select(product => product.GetProperty("productId").GetString()!)];

    private static string[] Strings(JsonElement element, string property)
        => [.. element.GetProperty(property).EnumerateArray().Select(entry => entry.GetString()!)];
}
