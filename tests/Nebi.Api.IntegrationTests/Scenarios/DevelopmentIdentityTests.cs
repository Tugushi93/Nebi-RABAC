using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Nebi.Api.Development;
using Nebi.Api.IntegrationTests.Infrastructure;

namespace Nebi.Api.IntegrationTests.Scenarios;

/// <summary>
/// The Development Identity module, driven through the running application.
/// </summary>
/// <remarks>
/// The question these answer is not "does it return a token" but "is the token honest": does it
/// assert exactly what the access configuration says about that user, and nothing the caller
/// would like it to say. Every assertion about reach is made by sending the token through the
/// ordinary pipeline and looking at what the destination received.
/// </remarks>
public class DevelopmentIdentityTests : IAsyncLifetime
{
    private readonly DevelopmentIdentityTestEnvironment _environment = new();

    public Task InitializeAsync() => _environment.InitializeAsync();

    public Task DisposeAsync() => _environment.DisposeAsync();

    // ---- what the module knows -----------------------------------------------------------------

    [Fact]
    public async Task The_user_list_is_the_access_configuration_rather_than_a_copy_of_it()
    {
        var users = await ListUsersAsync();

        // Seeded users, read through the public contract. If this list were maintained here it
        // would be this assertion, and only this assertion, that kept it true.
        Assert.Contains(users, user => user.GetProperty("userId").GetString() == "user-nino");
        Assert.Contains(users, user => user.GetProperty("userId").GetString() == "user-keti");

        // Status comes from the configuration too, so a disabled user is visible as one.
        var ana = users.Single(user => user.GetProperty("userId").GetString() == "user-ana");
        Assert.Equal("Disabled", ana.GetProperty("status").GetString());
    }

    [Fact]
    public async Task A_disabled_membership_is_listed_but_not_offered_to_a_token()
    {
        var levan = (await ListUsersAsync())
            .Single(user => user.GetProperty("userId").GetString() == "user-levan");

        var organizations = levan.GetProperty("organizations").EnumerateArray().ToList();

        var orgB = organizations.Single(entry => entry.GetProperty("organizationId").GetString() == "org-b");

        Assert.Equal("Disabled", orgB.GetProperty("membershipStatus").GetString());
        Assert.False(orgB.GetProperty("assertedByToken").GetBoolean());

        var orgA = organizations.Single(entry => entry.GetProperty("organizationId").GetString() == "org-a");

        Assert.True(orgA.GetProperty("assertedByToken").GetBoolean());
    }

    // ---- what a token may say ------------------------------------------------------------------

    [Fact]
    public async Task The_response_carries_the_token_its_type_and_when_it_expires()
    {
        var token = await IssueAsync("user-nino");

        Assert.Equal("Bearer", token.TokenType);
        Assert.NotEmpty(token.AccessToken);
        Assert.Equal(15 * 60, token.ExpiresInSeconds);
        Assert.True(token.ExpiresAtUtc > DateTimeOffset.UtcNow);
        Assert.Equal(["org-a"], token.Organizations);
    }

    [Fact]
    public async Task A_token_asserts_the_memberships_the_configuration_records_not_the_ones_asked_for()
    {
        // Everything beyond userId is unknown to the contract. Sending it anyway is the case that
        // matters: a caller who wants org-b, a role and a permission must get none of them.
        var response = await _environment.Client.PostAsync(
            "/dev/token",
            new StringContent(
                """
                {
                  "userId": "user-levan",
                  "organizations": [ "org-a", "org-b" ],
                  "roles": [ "administrator" ],
                  "permissions": [ "hr.employee.update" ]
                }
                """,
                Encoding.UTF8,
                "application/json"));

        response.EnsureSuccessStatusCode();

        var token = (await response.Content.ReadFromJsonAsync<DevelopmentTokenResponse>())!;

        Assert.Equal(["org-a"], token.Organizations);

        var claims = Claims(token.AccessToken);

        Assert.Equal("user-levan", claims.GetProperty("sub").GetString());
        Assert.Equal("org-a", claims.GetProperty("org").GetString());
        Assert.False(claims.TryGetProperty("roles", out _));
        Assert.False(claims.TryGetProperty("permissions", out _));
    }

    [Fact]
    public async Task A_user_the_configuration_does_not_hold_gets_no_token()
    {
        var response = await _environment.Client.PostAsJsonAsync("/dev/token", new { userId = "user-nobody" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

        Assert.Equal("unknown_development_user", problem.GetProperty("reasonCode").GetString());
    }

    // ---- what a token can reach ------------------------------------------------------------------

    [Fact]
    public async Task An_issued_token_is_validated_by_the_ordinary_bearer_handler_and_forwarded()
    {
        var token = await IssueAsync("user-nino");

        var response = await SendAsync(HttpMethod.Get, "/hr/employees", token, "org-a");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("/employees", _environment.ForwardedPaths);
    }

    [Fact]
    public async Task The_scope_of_the_grant_still_decides_what_an_issued_token_reaches()
    {
        var token = await IssueAsync("user-nino");

        // Nino holds hr.employee.update, scoped to Finance. A token changes none of that.
        var outside = await SendAsync(HttpMethod.Put, "/hr/employees/emp-a-it-1", token, "org-a");

        Assert.Equal(HttpStatusCode.Forbidden, outside.StatusCode);
        Assert.Equal("target_outside_scope", await ReasonCodeAsync(outside));
        Assert.False(_environment.Forwarded);

        var inside = await SendAsync(HttpMethod.Put, "/hr/employees/emp-a-finance-1", token, "org-a");

        Assert.Equal(HttpStatusCode.OK, inside.StatusCode);
        Assert.Contains("/employees/emp-a-finance-1", _environment.ForwardedPaths);
    }

    [Fact]
    public async Task An_organization_the_token_does_not_assert_cannot_be_selected_by_header()
    {
        // Levan's org-b membership is disabled, so the token does not carry org-b. Asking for it
        // in the header is the whole attack the old caller-supplied list made unnecessary.
        var token = await IssueAsync("user-levan");

        var response = await SendAsync(HttpMethod.Get, "/hr/employees", token, "org-b");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("organization_not_a_member", await ReasonCodeAsync(response));
        Assert.False(_environment.Forwarded);
    }

    [Fact]
    public async Task A_disabled_user_is_refused_even_holding_a_valid_token()
    {
        var token = await IssueAsync("user-ana");

        var response = await SendAsync(HttpMethod.Get, "/hr/employees", token, "org-a");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("user_disabled", await ReasonCodeAsync(response));
        Assert.False(_environment.Forwarded);
    }

    [Fact]
    public async Task A_request_without_a_token_is_still_refused()
    {
        var response = await _environment.Client.GetAsync("/hr/employees");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(_environment.Forwarded);
    }

    // ---- who may reach the module ----------------------------------------------------------------

    [Theory]
    [InlineData(null)]              // in-process: no network peer at all
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    [InlineData("::ffff:127.0.0.1")] // IPv4 loopback over a dual-stack socket
    public void Loopback_callers_are_local(string? address)
        => Assert.True(DevelopmentIdentityEndpoints.IsLocalAddress(
            address is null ? null : IPAddress.Parse(address)));

    [Theory]
    [InlineData("10.0.0.5")]
    [InlineData("192.168.1.20")]
    [InlineData("203.0.113.7")]
    [InlineData("2001:db8::1")]
    [InlineData("::ffff:203.0.113.7")]
    public void Everyone_else_is_not(string address)
        => Assert.False(DevelopmentIdentityEndpoints.IsLocalAddress(IPAddress.Parse(address)));

    // ---- helpers ----------------------------------------------------------------------------------

    private async Task<List<JsonElement>> ListUsersAsync()
    {
        var response = await _environment.Client.GetAsync("/dev/users");

        response.EnsureSuccessStatusCode();

        return [.. JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.EnumerateArray()];
    }

    private async Task<DevelopmentTokenResponse> IssueAsync(string userId)
    {
        var response = await _environment.Client.PostAsJsonAsync("/dev/token", new { userId });

        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<DevelopmentTokenResponse>())!;
    }

    private Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        DevelopmentTokenResponse token,
        string organization)
    {
        var request = new HttpRequestMessage(method, path);

        request.Headers.Authorization = new AuthenticationHeaderValue(token.TokenType, token.AccessToken);
        request.Headers.Add("X-Nebi-Active-Organization", organization);

        if (method == HttpMethod.Put || method == HttpMethod.Post)
        {
            request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        }

        return _environment.Client.SendAsync(request);
    }

    private static async Task<string?> ReasonCodeAsync(HttpResponseMessage response)
    {
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

        return body.TryGetProperty("reasonCode", out var reasonCode) ? reasonCode.GetString() : null;
    }

    /// <summary>The token's payload, decoded without validating it: these tests read, not trust.</summary>
    private static JsonElement Claims(string accessToken)
    {
        var payload = accessToken.Split('.')[1].Replace('-', '+').Replace('_', '/');

        payload = payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=');

        return JsonDocument.Parse(Convert.FromBase64String(payload)).RootElement.Clone();
    }
}
