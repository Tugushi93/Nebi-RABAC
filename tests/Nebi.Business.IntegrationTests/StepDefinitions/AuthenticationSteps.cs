using Nebi.AccessManagement.MockData.Domain.Entities;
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

    [Given("{string} is signed in to {string}")]
    [When("{string} signs in to {string}")]
    public Task GivenUserIsSignedInTo(string userId, string organization)
        => _state.ActAsAsync(_state.Resolve(userId), _state.Resolve(organization));

    /// <summary>
    /// A session in a business product rather than in the administrative application: the token a
    /// product gateway would present. It names the product, and it opens no administrative context.
    /// </summary>
    [Given("{string} is signed in to {string} for product {string}")]
    [When("{string} signs in to {string} for product {string}")]
    public Task GivenUserIsSignedInToAProduct(string userId, string organization, string productId)
        => _state.ActAsAsync(_state.Resolve(userId), _state.Resolve(organization), productId);

    [Given("the organization administrator of {string} is signed in as {string}")]
    public Task GivenTheOrganizationAdministratorIsSignedInAs(string organization, string userId)
    {
        _state.Remember($"administrator of {organization}", _state.Resolve(userId));

        return _state.ActAsAsync(_state.Resolve(userId), _state.Resolve(organization));
    }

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

    /// <summary>
    /// Switches one organization membership off, or back on.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>A different business operation from disabling an account.</b> The account stays active
    /// and every other membership of the same user is untouched; what changes is one
    /// <c>OrganizationMembership.Status</c>, which is what "this person has left this
    /// organization" means.
    /// </para>
    /// <para>
    /// The boundary is the same one the account steps use, and for the same reason: membership is
    /// owned by the identity system. Access Management has no endpoint for it —
    /// <c>/groups/{id}/members</c> is <em>group</em> membership, a different relationship — and
    /// adding one so a test could reach it would be production surface built for the test. The
    /// fixture reads the live configuration through <c>IAccessConfigurationReader</c>, the
    /// module's own public read contract, changes the one row, and restarts the host on the
    /// result. Everything the scenario configured survives, and the real engine answers every
    /// question on both sides of the transition.
    /// </para>
    /// </remarks>
    [Given("the membership of {string} in {string} is disabled")]
    [When("the membership of {string} in {string} is disabled")]
    public Task WhenAMembershipIsDisabled(string userId, string organization)
        => SetMembershipStatusAsync(userId, organization, EntityStatus.Disabled);

    [Given("the membership of {string} in {string} is reactivated")]
    [When("the membership of {string} in {string} is reactivated")]
    public Task WhenAMembershipIsReactivated(string userId, string organization)
        => SetMembershipStatusAsync(userId, organization, EntityStatus.Active);

    private Task SetMembershipStatusAsync(string userId, string organization, EntityStatus status)
    {
        var id = _state.Resolve(userId);
        var organizationId = _state.Resolve(organization);

        return _state.RestartWithAsync(tables =>
        {
            var membership = tables.OrganizationMemberships.FirstOrDefault(candidate =>
                string.Equals(candidate.UserId, id, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(candidate.OrganizationId, organizationId, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException(
                    $"No membership of '{organizationId}' for user '{id}' in the access configuration.");

            return tables with
            {
                OrganizationMemberships =
                [
                    .. tables.OrganizationMemberships.Select(candidate =>
                        candidate == membership ? membership with { Status = status } : candidate)
                ]
            };
        });
    }

    /// <summary>
    /// Gives a user a membership of an organization they do not yet belong to.
    /// </summary>
    /// <remarks>
    /// Memberships arrive from the identity system, so a scenario that needs a user in a third
    /// organization provisions one at the same boundary the status transitions use rather than
    /// having the seed carry a row that exists only for one test.
    /// </remarks>
    /// <summary>
    /// Takes the membership row away entirely, rather than switching it off.
    /// </summary>
    /// <remarks>
    /// Removal is not an operation Access Management offers; like the status change, it belongs to
    /// the identity system, so it is performed at the same fixture boundary. The published
    /// configuration is validated as a whole on restart, which means a membership still carrying
    /// group memberships cannot simply vanish — the scenarios that use this say so explicitly.
    /// </remarks>
    [Given("the membership of {string} in {string} is removed")]
    [When("the membership of {string} in {string} is removed")]
    public Task WhenAMembershipIsRemoved(string userId, string organization)
    {
        var id = _state.Resolve(userId);
        var organizationId = _state.Resolve(organization);

        return _state.RestartWithAsync(tables =>
        {
            var membership = tables.OrganizationMemberships.FirstOrDefault(candidate =>
                string.Equals(candidate.UserId, id, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(candidate.OrganizationId, organizationId, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException(
                    $"No membership of '{organizationId}' for user '{id}' in the access configuration.");

            return tables with
            {
                OrganizationMemberships =
                [
                    .. tables.OrganizationMemberships.Where(candidate => candidate != membership)
                ],
                GroupMemberships =
                [
                    .. tables.GroupMemberships.Where(link => !string.Equals(
                        link.OrganizationMembershipId, membership.MembershipId, StringComparison.OrdinalIgnoreCase))
                ]
            };
        });
    }

    [Given("{string} also belongs to {string}")]
    public Task GivenTheUserAlsoBelongsTo(string userId, string organization)
    {
        var id = _state.Resolve(userId);
        var organizationId = _state.Resolve(organization);

        return _state.RestartWithAsync(tables =>
        {
            if (tables.OrganizationMemberships.Any(candidate =>
                    string.Equals(candidate.UserId, id, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(candidate.OrganizationId, organizationId, StringComparison.OrdinalIgnoreCase)))
            {
                return tables;
            }

            return tables with
            {
                OrganizationMemberships =
                [
                    .. tables.OrganizationMemberships,
                    new OrganizationMembership(
                        $"mem-{id.Replace("user-", string.Empty)}-{organizationId.Replace("org-", string.Empty)}",
                        id,
                        organizationId,
                        EntityStatus.Active)
                ]
            };
        });
    }

    /// <summary>
    /// Reads one membership row straight out of the live configuration.
    /// </summary>
    /// <remarks>
    /// For the assertions that have to distinguish "the account is off" from "this membership is
    /// off". No endpoint reports membership status, so this observes it at the same read boundary
    /// the transition is made at.
    /// </remarks>
    [Then("the account of {string} is {string}")]
    public void ThenTheAccountIs(string userId, string status)
    {
        var id = _state.Resolve(userId);

        var user = _state.Application.CaptureConfiguration().Users
            .FirstOrDefault(candidate => string.Equals(candidate.UserId, id, StringComparison.OrdinalIgnoreCase));

        Assert.True(user is not null, $"No user '{id}' in the access configuration.");

        Assert.True(
            string.Equals(user!.Status.ToString(), status, StringComparison.OrdinalIgnoreCase),
            $"Expected the account of '{id}' to be {status}, got {user.Status}. " +
            "Disabling a membership must leave the account alone.");
    }

    [Then("the membership of {string} in {string} is {string}")]
    public void ThenTheMembershipIs(string userId, string organization, string status)
    {
        var id = _state.Resolve(userId);
        var organizationId = _state.Resolve(organization);

        var membership = _state.Application.CaptureConfiguration().OrganizationMemberships
            .FirstOrDefault(candidate =>
                string.Equals(candidate.UserId, id, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(candidate.OrganizationId, organizationId, StringComparison.OrdinalIgnoreCase));

        Assert.True(membership is not null, $"No membership of '{organizationId}' for '{id}'.");

        Assert.True(
            string.Equals(membership!.Status.ToString(), status, StringComparison.OrdinalIgnoreCase),
            $"Expected the membership of '{id}' in '{organizationId}' to be {status}, got {membership.Status}.");
    }

    [Then("{string} holds exactly {int} organization memberships")]
    public void ThenTheUserHoldsMemberships(string userId, int count)
    {
        var id = _state.Resolve(userId);

        var memberships = _state.Application.CaptureConfiguration().OrganizationMemberships
            .Where(candidate => string.Equals(candidate.UserId, id, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        Assert.True(
            memberships.Length == count,
            $"Expected {count} membership(s) for '{id}', got {memberships.Length}: " +
            string.Join(", ", memberships.Select(m => $"{m.OrganizationId}={m.Status}")));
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
    {
        // An administrative session in the organization the user eligibly belongs to, or none
        // for platform authority: the same request the sign-in steps make.
        var id = _state.Resolve(userId);
        var users = await _state.Client.GetDevelopmentUsersAsync();
        var organization = users.Json.EnumerateArray()
            .Where(user => string.Equals(user.GetProperty("userId").GetString(), id, StringComparison.OrdinalIgnoreCase))
            .SelectMany(user => user.GetProperty("organizations").EnumerateArray())
            .Where(membership => membership.GetProperty("eligibleForToken").GetBoolean())
            .Select(membership => membership.GetProperty("organizationId").GetString())
            .OrderBy(organizationId => organizationId, StringComparer.Ordinal)
            .FirstOrDefault();

        _state.LastResponse = await _state.Client.RequestTokenAsync(id, organization, Clients.NebiClient.AdministrativeContext);
    }

    [When("a development token is requested for {string} in {string} for product {string}")]
    public async Task WhenADevelopmentTokenIsRequestedFor(string userId, string organization, string productId)
        => _state.LastResponse = await _state.Client.RequestTokenAsync(
            _state.Resolve(userId),
            string.IsNullOrWhiteSpace(organization) ? null : _state.Resolve(organization),
            productId);

    [When("a development token is requested with no organization for {string} for product {string}")]
    public async Task WhenADevelopmentTokenIsRequestedWithoutOrganization(string userId, string productId)
        => _state.LastResponse = await _state.Client.RequestTokenAsync(_state.Resolve(userId), null, productId);

    [Then("the token is refused with reason {string}")]
    public void ThenTheTokenIsRefusedWithReason(string reasonCode)
    {
        Assert.True(_state.LastResponse!.StatusCode == 400, $"Expected the token to be refused with HTTP 400. {_state.LastResponse.Describe()}");

        var actual = _state.LastResponse.Json.GetProperty("reasonCode").GetString();

        Assert.True(
            string.Equals(actual, reasonCode, StringComparison.Ordinal),
            $"Expected the token refusal reason {reasonCode}, got {actual}. {_state.LastResponse.Describe()}");
    }

    [Then("the token names organization {string}")]
    public void ThenTheTokenNamesOrganization(string organization)
    {
        var expected = _state.Resolve(organization);
        var actual = _state.LastResponse!.Json.GetProperty("organizationId").GetString();

        Assert.True(
            string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase),
            $"Expected the token to name organization {expected}, got {actual ?? "(none)"}.");

        var claim = TokenClaims().TryGetProperty("org", out var org) ? org.GetString() : null;
        Assert.True(string.Equals(claim, expected, StringComparison.OrdinalIgnoreCase), $"Expected the org claim {expected}, got {claim ?? "(none)"}.");
    }

    [Then("the token names product {string}")]
    public void ThenTheTokenNamesProduct(string productId)
    {
        var actual = _state.LastResponse!.Json.GetProperty("productId").GetString();

        Assert.True(string.Equals(actual, productId, StringComparison.Ordinal), $"Expected the token to name product {productId}, got {actual}.");

        var claim = TokenClaims().TryGetProperty("productId", out var product) ? product.GetString() : null;
        Assert.True(string.Equals(claim, productId, StringComparison.Ordinal), $"Expected the productId claim {productId}, got {claim ?? "(none)"}.");
    }

    [Then("the token identifies {string}")]
    public void ThenTheTokenIdentifies(string userId)
    {
        var expected = _state.Resolve(userId);
        var claim = TokenClaims().GetProperty("sub").GetString();

        Assert.True(string.Equals(claim, expected, StringComparison.OrdinalIgnoreCase), $"Expected the sub claim {expected}, got {claim}.");
    }

    private System.Text.Json.JsonElement TokenClaims()
    {
        var accessToken = _state.LastResponse!.Json.GetProperty("accessToken").GetString()!;
        var payload = accessToken.Split('.')[1].Replace('-', '+').Replace('_', '/');

        payload = payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=');

        return System.Text.Json.JsonDocument.Parse(Convert.FromBase64String(payload)).RootElement.Clone();
    }

    [When("the development users are listed")]
    public async Task WhenTheDevelopmentUsersAreListed()
        => _state.LastResponse = await _state.Client.GetDevelopmentUsersAsync();

    [Then("development user {string} may select organization {string} for products {string}")]
    public void ThenDevelopmentUserMaySelect(string userId, string organizationId, string products)
    {
        var membership = DevelopmentMembership(userId, organizationId);

        Assert.True(membership.HasValue, $"Development user '{userId}' lists no membership of '{organizationId}'.");
        Assert.True(membership!.Value.GetProperty("eligibleForToken").GetBoolean(), $"Expected '{userId}' to be eligible for a token in '{organizationId}'.");

        var expected = PlatformSteps.Split(products).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        var actual = membership.Value.GetProperty("products").EnumerateArray().Select(entry => entry.GetString()!).OrderBy(id => id, StringComparer.Ordinal).ToArray();

        Assert.True(
            expected.SequenceEqual(actual, StringComparer.OrdinalIgnoreCase),
            $"Expected '{userId}' in '{organizationId}' to select [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}].");
    }

    [Then("development user {string} may not select organization {string}")]
    public void ThenDevelopmentUserMayNotSelect(string userId, string organizationId)
    {
        var membership = DevelopmentMembership(userId, organizationId);

        Assert.False(
            membership.HasValue && membership.Value.GetProperty("eligibleForToken").GetBoolean(),
            $"Expected '{userId}' not to be eligible for a token in '{organizationId}'.");
    }

    [Then("development user {string} is a platform administrator with no eligible organization")]
    public void ThenDevelopmentUserIsPlatformAdministrator(string userId)
    {
        var user = DevelopmentUser(userId);

        Assert.True(user.GetProperty("platformAdministrator").GetBoolean(), $"Expected '{userId}' to be flagged as a platform administrator.");
        Assert.True(
            user.GetProperty("organizations").EnumerateArray().All(membership => !membership.GetProperty("eligibleForToken").GetBoolean()),
            $"Expected '{userId}' to have no eligible organization membership.");
    }

    [Then("the development users list carries no roles and no permissions")]
    public void ThenTheDevelopmentUsersListCarriesNoRights()
    {
        var body = _state.LastResponse!.Body;

        Assert.False(body.Contains("\"roles\"", StringComparison.OrdinalIgnoreCase), "The identities list must not describe roles.");
        Assert.False(body.Contains("\"permissions\"", StringComparison.OrdinalIgnoreCase), "The identities list must not describe permissions.");
        Assert.False(body.Contains("\"assignments\"", StringComparison.OrdinalIgnoreCase), "The identities list must not describe assignments.");
    }

    private System.Text.Json.JsonElement DevelopmentUser(string userId)
    {
        var id = _state.Resolve(userId);
        var user = _state.LastResponse!.Json.EnumerateArray()
            .FirstOrDefault(entry => string.Equals(entry.GetProperty("userId").GetString(), id, StringComparison.OrdinalIgnoreCase));

        Assert.True(user.ValueKind != System.Text.Json.JsonValueKind.Undefined, $"No development user '{id}' is listed.");

        return user;
    }

    private System.Text.Json.JsonElement? DevelopmentMembership(string userId, string organizationId)
    {
        var id = _state.Resolve(organizationId);
        var membership = DevelopmentUser(userId).GetProperty("organizations").EnumerateArray()
            .FirstOrDefault(entry => string.Equals(entry.GetProperty("organizationId").GetString(), id, StringComparison.OrdinalIgnoreCase));

        return membership.ValueKind == System.Text.Json.JsonValueKind.Undefined ? null : membership;
    }

    [Then("the token asserts no organization membership")]
    public void ThenTheTokenAssertsNoOrganizationMembership()
    {
        var organization = _state.LastResponse!.Json.TryGetProperty("organizationId", out var value) && value.ValueKind == System.Text.Json.JsonValueKind.String
            ? value.GetString()
            : null;

        Assert.True(
            organization is null,
            "Platform authority is not an organization membership, so the token must assert none. " +
            $"It asserted: {organization}.");

        Assert.False(TokenClaims().TryGetProperty("org", out _), "The token must carry no org claim.");
    }

    [Then("the token asserts membership of {string}")]
    public void ThenTheTokenAssertsMembershipOf(string organizationId)
        => ThenTheTokenNamesOrganization(organizationId);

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
