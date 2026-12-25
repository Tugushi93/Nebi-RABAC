using System.Text.Json;
using Nebi.Business.IntegrationTests.Fixtures;
using Reqnroll;

namespace Nebi.Business.IntegrationTests.StepDefinitions;

/// <summary>
/// Steps over the development identities listing, used by the Extended-dataset scenarios to show
/// that the host really started on the Extended profile and that its people are reachable the
/// way a developer sees them in Swagger.
/// </summary>
[Binding]
public sealed class ExtendedDatasetSteps
{
    private readonly ScenarioState _state;

    public ExtendedDatasetSteps(ScenarioState state) => _state = state;

    private JsonElement Users()
    {
        var response = _state.LastResponse ?? throw new InvalidOperationException("No response yet.");
        Assert.True(response.IsSuccess, $"Listing the development users failed. {response.Describe()}");
        return response.Json;
    }

    [Then("at least {int} development users are listed")]
    public void ThenAtLeastUsersAreListed(int count)
    {
        var actual = Users().EnumerateArray().Count();
        Assert.True(actual >= count, $"Expected at least {count} development users, got {actual}.");
    }

    [Then("at most {int} development users are listed")]
    public void ThenAtMostUsersAreListed(int count)
    {
        var actual = Users().EnumerateArray().Count();
        Assert.True(actual <= count, $"Expected at most {count} development users, got {actual}.");
    }

    [Then("development user {string} is listed with status {string}")]
    public void ThenDevelopmentUserIsListedWithStatus(string userId, string status)
    {
        var user = Users().EnumerateArray().FirstOrDefault(entry => entry.GetProperty("userId").GetString() == userId);
        Assert.True(user.ValueKind == JsonValueKind.Object, $"Development user '{userId}' is not listed.");
        Assert.Equal(status, user.GetProperty("status").GetString());
    }

    [Then("development user {string} is not listed")]
    public void ThenDevelopmentUserIsNotListed(string userId)
        => Assert.DoesNotContain(Users().EnumerateArray(), entry => entry.GetProperty("userId").GetString() == userId);
}
