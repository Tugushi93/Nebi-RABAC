using Nebi.Business.IntegrationTests.Clients;
using Nebi.Business.IntegrationTests.Fixtures;
using Reqnroll;

namespace Nebi.Business.IntegrationTests.StepDefinitions;

/// <summary>
/// The question a product service asks before it lists a collection: which of these rows may this
/// caller see.
/// </summary>
/// <remarks>
/// <para>
/// Every one of these goes over HTTP to the real <c>POST /authz/resolve-scope</c>. Nothing is
/// mocked and no reach is computed in the test; the scenario says which reach the agreed rules
/// require and the real engine either agrees or the scenario fails.
/// </para>
/// <para>
/// The contract has four outcomes a listing must tell apart without reading identifiers: a
/// denial, an unscoped reach, a restricted reach over exactly the listed identifiers, and an
/// unrestricted reach from an explicit wildcard row. Each has a step of its own, so a scenario
/// cannot pass by confusing two of them.
/// </para>
/// </remarks>
[Binding]
public sealed class CollectionScopeSteps
{
    private readonly ScenarioState _state;

    public CollectionScopeSteps(ScenarioState state) => _state = state;

    // ---- asking ---------------------------------------------------------------------------------

    [When("a product service resolves the scope of {string} for {string} in {string} of {string}")]
    public async Task WhenTheScopeIsResolved(string userId, string permissionKey, string productId, string organization)
        => _state.LastScope = await _state.Client.ResolveScopeAsync(
            _state.Resolve(userId), _state.Resolve(organization), productId, permissionKey);

    [When("a product service resolves with the service token {string} the scope of {string} for {string} in {string} of {string}")]
    public async Task WhenTheScopeIsResolvedWithAServiceToken(string serviceToken, string userId, string permissionKey, string productId, string organization)
        => _state.LastScope = await _state.Client.ResolveScopeAsync(
            _state.Resolve(userId), _state.Resolve(organization), productId, permissionKey, serviceToken: serviceToken);

    [When("a product service resolves the scope with no permission key for {string} in {string} of {string}")]
    public async Task WhenTheScopeIsResolvedWithoutAKey(string userId, string productId, string organization)
        => _state.LastScope = await _state.Client.ResolveScopeAsync(
            _state.Resolve(userId), _state.Resolve(organization), productId, permissionKey: string.Empty);

    // ---- the four outcomes ------------------------------------------------------------------------

    [Then("the scope is denied")]
    public void ThenTheScopeIsDenied()
    {
        var scope = RequireAnswer();

        Assert.False(scope.Allowed, $"Expected the scope to be denied, but a reach was returned. {scope.Response.Describe()}");
        Assert.True(scope.Scope is null, $"A denial must carry no scope. {scope.Response.Describe()}");
    }

    [Then("the scope is unscoped")]
    public void ThenTheScopeIsUnscoped() => ExpectKind("Unscoped");

    [Then("the scope is restricted")]
    public void ThenTheScopeIsRestricted() => ExpectKind("Restricted");

    [Then("the scope is unrestricted")]
    public void ThenTheScopeIsUnrestricted() => ExpectKind("Unrestricted");

    [Then("the scope reason is {string}")]
    public void ThenTheScopeReasonIs(string reason)
    {
        var scope = RequireAnswer();

        Assert.True(
            string.Equals(scope.Reason, reason, StringComparison.Ordinal),
            $"Expected the scope reason '{reason}', got '{scope.Reason}'. {scope.Response.Describe()}");
    }

    [Then("the scope dimension is {string}")]
    public void ThenTheScopeDimensionIs(string dimension)
    {
        var scope = RequireReach();

        Assert.True(
            string.Equals(scope.Dimension, dimension, StringComparison.Ordinal),
            $"Expected the dimension '{dimension}', got '{scope.Dimension}'. {scope.Response.Describe()}");
    }

    // ---- what the reach contains ---------------------------------------------------------------------

    [Then("the scope lists exactly the directory groups {string}")]
    public void ThenTheScopeListsTheDirectoryGroups(string ids) => ExpectIds("directoryGroupIds", ids);

    [Then("the scope lists no directory groups")]
    public void ThenTheScopeListsNoDirectoryGroups() => ExpectIds("directoryGroupIds", string.Empty);

    [Then("the scope lists exactly the persons {string}")]
    public void ThenTheScopeListsThePersons(string ids) => ExpectIds("personIds", ids);

    [Then("the scope lists no persons")]
    public void ThenTheScopeListsNoPersons() => ExpectIds("personIds", string.Empty);

    [Then("the scope lists exactly the brands {string}")]
    public void ThenTheScopeListsTheBrands(string ids) => ExpectIds("brandIds", ids);

    [Then("the scope lists no brands")]
    public void ThenTheScopeListsNoBrands() => ExpectIds("brandIds", string.Empty);

    [Then("the scope covers everyone in the organization")]
    public void ThenTheScopeCoversEveryone()
        => Assert.True(RequireReach().Flag("everyoneInOrganization"), $"Expected an explicit EveryoneInOrganization reach. {Describe()}");

    [Then("the scope does not cover everyone in the organization")]
    public void ThenTheScopeDoesNotCoverEveryone()
        => Assert.False(RequireReach().Flag("everyoneInOrganization"), $"Expected no EveryoneInOrganization reach. {Describe()}");

    [Then("the scope covers all brands of the organization")]
    public void ThenTheScopeCoversAllBrands()
        => Assert.True(RequireReach().Flag("allBrandsOfOrganization"), $"Expected an explicit AllBrandsOfOrganization reach. {Describe()}");

    [Then("the scope does not cover all brands of the organization")]
    public void ThenTheScopeDoesNotCoverAllBrands()
        => Assert.False(RequireReach().Flag("allBrandsOfOrganization"), $"Expected no AllBrandsOfOrganization reach. {Describe()}");

    [Then("the scope was collected from assignments {string}")]
    public void ThenTheScopeWasCollectedFrom(string assignments)
    {
        var scope = RequireAnswer();

        var expected = PlatformSteps.Split(assignments).Select(_state.Resolve).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        var actual = scope.Via.OrderBy(id => id, StringComparer.Ordinal).ToArray();

        Assert.True(
            expected.SequenceEqual(actual, StringComparer.OrdinalIgnoreCase),
            $"Expected via to be exactly [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}]. {scope.Response.Describe()}");
    }

    [Then("the scope was collected from no assignment")]
    public void ThenTheScopeWasCollectedFromNothing()
    {
        var scope = RequireAnswer();

        Assert.True(scope.Via.Count == 0, $"Expected via to be empty, got [{string.Join(", ", scope.Via)}].");
    }

    [Then("the scope endpoint answers HTTP {int}")]
    public void ThenTheScopeEndpointAnswers(int status)
    {
        var scope = Answer();

        Assert.True(scope.StatusCode == status, $"Expected HTTP {status} from the scope endpoint, got {scope.Response.Describe()}");
    }

    [Then("no scope is offered")]
    public void ThenNoScopeIsOffered()
    {
        var scope = Answer();

        Assert.False(
            scope.Response.Body.Contains("\"allowed\"", StringComparison.Ordinal),
            $"A malformed request must not be answered with a reach: a service would read it as a verdict. {scope.Response.Describe()}");
    }

    // ---- plumbing ---------------------------------------------------------------------------------------

    private void ExpectKind(string kind)
    {
        var scope = RequireReach();

        Assert.True(
            string.Equals(scope.Kind, kind, StringComparison.Ordinal),
            $"Expected a {kind} reach, got {scope.Kind}. {scope.Response.Describe()}");
    }

    private void ExpectIds(string property, string ids)
    {
        var scope = RequireReach();

        var expected = PlatformSteps.Split(ids).Select(_state.Resolve).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        var actual = scope.Ids(property).OrderBy(id => id, StringComparer.Ordinal).ToArray();

        Assert.True(
            expected.SequenceEqual(actual, StringComparer.OrdinalIgnoreCase),
            $"Expected {property} to be exactly [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}]. {scope.Response.Describe()}");
    }

    private string Describe() => Answer().Response.Describe();

    private ScopeResolution Answer()
        => _state.LastScope ?? throw new InvalidOperationException("No scope has been resolved yet in this scenario.");

    /// <summary>The last resolution, insisting that the service actually answered the question.</summary>
    private ScopeResolution RequireAnswer()
    {
        var scope = Answer();

        Assert.True(scope.StatusCode == 200, $"A scope resolution must be answered with HTTP 200. {scope.Response.Describe()}");

        return scope;
    }

    /// <summary>The last resolution, insisting that it allowed and returned a reach.</summary>
    private ScopeResolution RequireReach()
    {
        var scope = RequireAnswer();

        Assert.True(scope.Allowed, $"Expected a reach, but the resolution was denied with '{scope.Reason}'. {scope.Response.Describe()}");
        Assert.True(scope.Scope is not null, $"An allowed resolution must carry a scope. {scope.Response.Describe()}");

        return scope;
    }
}
