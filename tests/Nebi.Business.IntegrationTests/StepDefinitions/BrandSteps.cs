using System.Text.Json;
using Nebi.Business.IntegrationTests.Clients;
using Nebi.Business.IntegrationTests.Fixtures;
using Reqnroll;

namespace Nebi.Business.IntegrationTests.StepDefinitions;

/// <summary>
/// Brands: created, renamed, switched on and off by the platform tier; made available per product
/// by the platform tier; read by a product that evaluates Brand scope.
/// </summary>
/// <remarks>
/// The platform owns the brand and its availability; a product owns nothing but the assignment
/// scope rows that name it. The steps mirror that split: the platform steps go to
/// <c>/api/platform</c>, the one product step goes to the product's own route.
/// </remarks>
[Binding]
public sealed class BrandSteps
{
    private readonly ScenarioState _state;

    public BrandSteps(ScenarioState state) => _state = state;

    // ---- the platform: brands of an organization -------------------------------------------------

    [When("a brand {string} is created in organization {string}")]
    public Task WhenABrandIsCreated(string name, string organization)
        => CreateBrandAsync(name, organization, products: null, label: null);

    [When("a brand {string} is created in organization {string} as {string}")]
    public Task WhenABrandIsCreatedAs(string name, string organization, string label)
        => CreateBrandAsync(name, organization, products: null, label);

    [When("a brand {string} is created in organization {string} for products {string}")]
    public Task WhenABrandIsCreatedForProducts(string name, string organization, string products)
        => CreateBrandAsync(name, organization, products, label: null);

    [When("a brand {string} is created in organization {string} for products {string} as {string}")]
    public Task WhenABrandIsCreatedForProductsAs(string name, string organization, string products, string label)
        => CreateBrandAsync(name, organization, products, label);

    [Given("a brand {string} exists in organization {string} as {string}")]
    public async Task GivenABrandExistsAs(string name, string organization, string label)
    {
        await CreateBrandAsync(name, organization, products: null, label);
        EnsurePrecondition($"creating brand '{name}' in {organization}");
    }

    [Given("a brand {string} exists in organization {string} for products {string} as {string}")]
    public async Task GivenABrandExistsForProductsAs(string name, string organization, string products, string label)
    {
        await CreateBrandAsync(name, organization, products, label);
        EnsurePrecondition($"creating brand '{name}' in {organization} for {products}");
    }

    [When("brand {string} is renamed to {string} in organization {string}")]
    public async Task WhenABrandIsRenamed(string brand, string name, string organization)
        => _state.LastResponse = await _state.Client.PlatformAsync(
            HttpMethod.Put,
            $"/organizations/{_state.Resolve(organization)}/brands/{_state.Resolve(brand)}",
            _state.Token,
            new { name });

    [Given("brand {string} is disabled in organization {string}")]
    [When("brand {string} is disabled in organization {string}")]
    public Task WhenABrandIsDisabled(string brand, string organization) => SetBrandStatusAsync(brand, organization, enabled: false);

    [Given("brand {string} is enabled in organization {string}")]
    [When("brand {string} is enabled in organization {string}")]
    public Task WhenABrandIsEnabled(string brand, string organization) => SetBrandStatusAsync(brand, organization, enabled: true);

    [When("the brands of organization {string} are listed")]
    public async Task WhenTheBrandsAreListed(string organization)
        => _state.LastResponse = await _state.Client.PlatformAsync(
            HttpMethod.Get, $"/organizations/{_state.Resolve(organization)}/brands", _state.Token);

    [When("brand {string} is read in organization {string}")]
    public async Task WhenABrandIsRead(string brand, string organization)
    {
        // There is no single-brand read; the list is the read, and the scenario names the one it
        // means. The response is narrowed to that brand so the brand assertions apply directly.
        await WhenTheBrandsAreListed(organization);

        if (!_state.LastResponse!.IsSuccess)
        {
            return;
        }

        var id = _state.Resolve(brand);
        var match = _state.LastResponse.Json.EnumerateArray()
            .FirstOrDefault(entry => string.Equals(entry.GetProperty("brandId").GetString(), id, StringComparison.OrdinalIgnoreCase));

        _state.LastResponse = match.ValueKind == JsonValueKind.Undefined
            ? new NebiResponse(System.Net.HttpStatusCode.NotFound, $"{{\"detail\":\"Brand {id} is not in the list.\"}}")
            : new NebiResponse(System.Net.HttpStatusCode.OK, match.GetRawText());
    }

    // ---- the platform: availability per product -------------------------------------------------------

    [Given("brand {string} is made available to {string} in organization {string}")]
    [When("brand {string} is made available to {string} in organization {string}")]
    public async Task WhenABrandIsMadeAvailable(string brand, string productId, string organization)
        => _state.LastResponse = await _state.Client.PlatformAsync(
            HttpMethod.Put,
            $"/organizations/{_state.Resolve(organization)}/products/{productId}/brands/{_state.Resolve(brand)}",
            _state.Token);

    [Given("brand {string} is withdrawn from {string} in organization {string}")]
    [When("brand {string} is withdrawn from {string} in organization {string}")]
    public async Task WhenABrandIsWithdrawn(string brand, string productId, string organization)
        => _state.LastResponse = await _state.Client.PlatformAsync(
            HttpMethod.Delete,
            $"/organizations/{_state.Resolve(organization)}/products/{productId}/brands/{_state.Resolve(brand)}",
            _state.Token);

    [When("the brands of {string} in organization {string} are listed by the platform")]
    public async Task WhenTheProductBrandsAreListed(string productId, string organization)
        => _state.LastResponse = await _state.Client.PlatformAsync(
            HttpMethod.Get, $"/organizations/{_state.Resolve(organization)}/products/{productId}/brands", _state.Token);

    // ---- the product: what it may be given a reach over -------------------------------------------------

    [When("the available brands of {string} in {string} are listed")]
    public async Task WhenTheAvailableBrandsAreListed(string productId, string organization)
        => _state.LastResponse = await _state.Client.AccessAsync(
            HttpMethod.Get, "/brands", _state.Token, NebiClient.Context(productId, _state.Resolve(organization)));

    // ---- assertions ---------------------------------------------------------------------------------------

    [Then("the brand is named {string}")]
    public void ThenTheBrandIsNamed(string name)
        => Assert.True(
            string.Equals(Body().GetProperty("name").GetString(), name, StringComparison.Ordinal),
            $"Expected the brand to be named '{name}', got '{Body().GetProperty("name").GetString()}'.");

    [Then("the brand is {string}")]
    public void ThenTheBrandIs(string status)
        => Assert.True(
            string.Equals(Body().GetProperty("status").GetString(), status, StringComparison.OrdinalIgnoreCase),
            $"Expected the brand to be {status}, got {Body().GetProperty("status").GetString()}.");

    [Then("the brand belongs to organization {string}")]
    public void ThenTheBrandBelongsTo(string organization)
        => Assert.Equal(_state.Resolve(organization), Body().GetProperty("organizationId").GetString());

    [Then("the brand is available in {string}")]
    public void ThenTheBrandIsAvailableIn(string products)
    {
        foreach (var productId in PlatformSteps.Split(products))
        {
            Assert.True(
                ProductAvailability(productId) == true,
                $"Expected the brand to be available in {productId}. Products: {DescribeProducts()}.");
        }
    }

    [Then("the brand is not available in {string}")]
    public void ThenTheBrandIsNotAvailableIn(string products)
    {
        foreach (var productId in PlatformSteps.Split(products))
        {
            Assert.True(
                ProductAvailability(productId) != true,
                $"Expected the brand not to be available in {productId}. Products: {DescribeProducts()}.");
        }
    }

    [Then("the brand is available in no product")]
    public void ThenTheBrandIsAvailableNowhere()
        => Assert.True(
            Body().GetProperty("products").EnumerateArray().All(product => !product.GetProperty("available").GetBoolean()),
            $"Expected the brand to be available nowhere. Products: {DescribeProducts()}.");

    [Then("the listed brands include {string}")]
    public void ThenTheListedBrandsInclude(string brand)
    {
        var ids = BrandIds();
        var expected = _state.Resolve(brand);

        Assert.True(ids.Contains(expected, StringComparer.OrdinalIgnoreCase), $"Expected brand '{expected}' in the list, got [{string.Join(", ", ids)}].");
    }

    [Then("the listed brands do not include {string}")]
    public void ThenTheListedBrandsDoNotInclude(string brand)
    {
        var ids = BrandIds();
        var expected = _state.Resolve(brand);

        Assert.False(ids.Contains(expected, StringComparer.OrdinalIgnoreCase), $"Expected brand '{expected}' not to be listed, got [{string.Join(", ", ids)}].");
    }

    [Then("exactly the brands {string} are listed")]
    public void ThenExactlyTheBrandsAreListed(string brands)
    {
        var expected = PlatformSteps.Split(brands).Select(_state.Resolve).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        var actual = BrandIds().OrderBy(id => id, StringComparer.Ordinal).ToArray();

        Assert.True(
            expected.SequenceEqual(actual, StringComparer.OrdinalIgnoreCase),
            $"Expected exactly [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}].");
    }

    [Then("brand {string} is listed as available")]
    public void ThenBrandIsListedAsAvailable(string brand)
        => Assert.True(ListedAvailability(brand) == true, $"Expected brand '{_state.Resolve(brand)}' to be listed as available. {Describe()}");

    [Then("brand {string} is listed as not available")]
    public void ThenBrandIsListedAsNotAvailable(string brand)
        => Assert.True(ListedAvailability(brand) == false, $"Expected brand '{_state.Resolve(brand)}' to be listed as not available. {Describe()}");

    [Then("every listed brand is available")]
    public void ThenEveryListedBrandIsAvailable()
        => Assert.True(
            Body().EnumerateArray().All(entry => entry.GetProperty("available").GetBoolean()),
            $"Expected every listed brand to be available. {Describe()}");

    // ---- plumbing ------------------------------------------------------------------------------------------

    private async Task CreateBrandAsync(string name, string organization, string? products, string? label)
    {
        var brandId = "brand-" + Slug(name) + "-" + _state.Nonce + "-" + _state.NextSequence();
        var productIds = products is null ? null : PlatformSteps.Split(products);

        _state.LastResponse = await _state.Client.PlatformAsync(
            HttpMethod.Post,
            $"/organizations/{_state.Resolve(organization)}/brands",
            _state.Token,
            productIds is null ? new { name, brandId } : new { name, brandId, productIds });

        if (_state.LastResponse.IsSuccess)
        {
            _state.Remember("the brand", brandId);

            if (label is not null)
            {
                _state.Remember(label, brandId);
            }
        }
    }

    private async Task SetBrandStatusAsync(string brand, string organization, bool enabled)
        => _state.LastResponse = await _state.Client.PlatformAsync(
            HttpMethod.Put,
            $"/organizations/{_state.Resolve(organization)}/brands/{_state.Resolve(brand)}/status",
            _state.Token,
            new { enabled });

    private JsonElement Body()
        => (_state.LastResponse ?? throw new InvalidOperationException("No request has been made yet.")).Json;

    private string Describe() => _state.LastResponse!.Describe();

    private string[] BrandIds()
        => [.. Body().EnumerateArray().Select(entry => entry.GetProperty("brandId").GetString()!)];

    private bool? ProductAvailability(string productId)
    {
        var product = Body().GetProperty("products").EnumerateArray()
            .FirstOrDefault(entry => string.Equals(entry.GetProperty("productId").GetString(), productId, StringComparison.OrdinalIgnoreCase));

        return product.ValueKind == JsonValueKind.Undefined ? null : product.GetProperty("available").GetBoolean();
    }

    private string DescribeProducts()
        => string.Join(", ", Body().GetProperty("products").EnumerateArray()
            .Select(p => $"{p.GetProperty("productId").GetString()}={p.GetProperty("status").GetString()}/{(p.GetProperty("available").GetBoolean() ? "available" : "unavailable")}"));

    private bool? ListedAvailability(string brand)
    {
        var id = _state.Resolve(brand);
        var entry = Body().EnumerateArray()
            .FirstOrDefault(candidate => string.Equals(candidate.GetProperty("brandId").GetString(), id, StringComparison.OrdinalIgnoreCase));

        return entry.ValueKind == JsonValueKind.Undefined ? null : entry.GetProperty("available").GetBoolean();
    }

    private void EnsurePrecondition(string what)
    {
        if (!_state.LastResponse!.IsSuccess)
        {
            throw new InvalidOperationException(
                $"Precondition failed while {what}. The scenario cannot prove anything from here. " + _state.LastResponse.Describe());
        }
    }

    private static string Slug(string name)
        => new(name.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
}
