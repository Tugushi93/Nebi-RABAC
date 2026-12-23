using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.Business.IntegrationTests.Fixtures;
using Reqnroll;

namespace Nebi.Business.IntegrationTests.StepDefinitions;

/// <summary>
/// Who is acting, and the real token that proves it.
/// </summary>
/// <remarks>
/// Every token here is minted by the Development Identity module and validated by the same JWT
/// bearer handler that would validate one from the identity provider. Nothing is forged and no
/// authentication is bypassed — a scenario that signs in as somebody is genuinely signed in as
/// them, and a scenario that signs in as nobody genuinely has no credential.
/// </remarks>
[Binding]
public sealed class AuthenticationSteps
{
    /// <summary>
    /// Who administers which organization in the seed.
    /// </summary>
    /// <remarks>
    /// Stated here rather than discovered at run time: the expected outcome of a scenario must
    /// come from the agreed configuration, not from asking the system what it currently thinks.
    /// </remarks>
    private static readonly Dictionary<string, string> AdministratorOf = new(StringComparer.OrdinalIgnoreCase)
    {
        ["org-a"] = "user-keti",
        ["org-b"] = "user-vato"
    };

    public const string PlatformAdministrator = "user-platform";

    private readonly ScenarioState _state;

    public AuthenticationSteps(ScenarioState state) => _state = state;

    [Given("the Platform Administrator is signed in")]
    public Task GivenThePlatformAdministratorIsSignedIn() => _state.ActAsAsync(PlatformAdministrator);

    [Given("the organization administrator of {string} is signed in")]
    public Task GivenTheOrganizationAdministratorIsSignedIn(string organizationId)
    {
        if (!AdministratorOf.TryGetValue(organizationId, out var userId))
        {
            throw new InvalidOperationException(
                $"The seed has no administrator for '{organizationId}'. Appoint one first, or use a seeded organization.");
        }

        _state.Remember($"administrator of {organizationId}", userId);

        return _state.ActAsAsync(userId);
    }

    [Given("{string} is signed in")]
    [When("{string} signs in")]
    public Task GivenUserIsSignedIn(string userId) => _state.ActAsAsync(_state.Resolve(userId));

    [Given("nobody is signed in")]
    public void GivenNobodyIsSignedIn()
        // Explicit rather than implied, because a feature with a Background may already have
        // signed somebody in. From here the next call carries no Authorization header at all.
        => _state.SignOut();

    /// <summary>
    /// Switches an account off, or back on, in the identity system.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Account status is not something Access Management owns — there is no endpoint for it, and
    /// adding one so that a test could reach it would be production surface built for the test.
    /// The fixture instead carries the whole live configuration into a freshly started
    /// application with the one row changed, which is what an identity system pushing a status
    /// change would amount to here.
    /// </para>
    /// <para>
    /// Everything the scenario configured survives the transition, and the real authorization
    /// engine answers every question before and after it.
    /// </para>
    /// </remarks>
    [Given("the account of {string} is disabled")]
    [When("the account of {string} is disabled")]
    public Task WhenAnAccountIsDisabled(string userId) => SetAccountStatusAsync(userId, EntityStatus.Disabled);

    [Given("the account of {string} is reactivated")]
    [When("the account of {string} is reactivated")]
    public Task WhenAnAccountIsReactivated(string userId) => SetAccountStatusAsync(userId, EntityStatus.Active);

    private Task SetAccountStatusAsync(string userId, EntityStatus status)
    {
        var id = _state.Resolve(userId);

        return _state.RestartWithAsync(tables =>
        {
            var user = tables.Users.FirstOrDefault(candidate =>
                string.Equals(candidate.UserId, id, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"No user '{id}' in the access configuration.");

            return tables with
            {
                Users = [.. tables.Users.Select(candidate => candidate == user ? user with { Status = status } : candidate)]
            };
        });
    }

    [Given("a forged token is presented")]
    public void GivenAForgedTokenIsPresented()
        // A syntactically plausible JWT that this application never signed. The real bearer
        // handler rejects it, which is the point: nothing here bypasses authentication.
        => _state.PresentForgedToken(
            "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9." +
            "eyJzdWIiOiJ1c2VyLWtldGkiLCJvcmdhbml6YXRpb25zIjpbIm9yZy1hIl19." +
            "not-a-signature-this-application-ever-produced");

    [When("a development token is requested for {string}")]
    public async Task WhenADevelopmentTokenIsRequested(string userId)
        => _state.LastResponse = await _state.Client.RequestTokenAsync(userId);

    [When("the development users are listed")]
    public async Task WhenTheDevelopmentUsersAreListed()
        => _state.LastResponse = await _state.Client.GetDevelopmentUsersAsync();

    [Then("the token asserts no organization membership")]
    public void ThenTheTokenAssertsNoOrganizationMembership()
    {
        var organizations = _state.LastResponse!.Json.GetProperty("organizations").EnumerateArray().ToArray();

        Assert.True(
            organizations.Length == 0,
            "Platform authority is not an organization membership, so the token must assert none. " +
            $"It asserted: {string.Join(", ", organizations.Select(o => o.GetString()))}.");
    }

    [Then("the token asserts membership of {string}")]
    public void ThenTheTokenAssertsMembershipOf(string organizationId)
    {
        var organizations = _state.LastResponse!.Json
            .GetProperty("organizations")
            .EnumerateArray()
            .Select(entry => entry.GetString())
            .ToArray();

        Assert.True(
            organizations.Contains(organizationId, StringComparer.OrdinalIgnoreCase),
            $"Expected the token to assert '{organizationId}', but it asserted: {string.Join(", ", organizations)}.");
    }

    [Then("the token carries no roles and no permissions")]
    public void ThenTheTokenCarriesNoRolesAndNoPermissions()
    {
        var accessToken = _state.LastResponse!.Json.GetProperty("accessToken").GetString()!;
        var payload = accessToken.Split('.')[1].Replace('-', '+').Replace('_', '/');

        payload = payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=');

        var claims = System.Text.Json.JsonDocument
            .Parse(Convert.FromBase64String(payload))
            .RootElement;

        Assert.False(
            claims.TryGetProperty("roles", out _),
            "Access is not in the token: a roles claim would mean a revocation waits out the token lifetime.");

        Assert.False(
            claims.TryGetProperty("permissions", out _),
            "Access is not in the token: a permissions claim would mean a revocation waits out the token lifetime.");
    }
}
