using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Nebi.Api.Development;
using Nebi.Api.IntegrationTests.Infrastructure;

namespace Nebi.Api.IntegrationTests.Scenarios;

/// <summary>
/// The development stand-in for the identity provider: a token for one user in one selected
/// organization and application context, validated against the access configuration.
/// </summary>
public class DevelopmentIdentityTests : IAsyncLifetime
{
    private const string Organizations = "/api/access-management/organizations";
    private const string AccessManagement = "access-management";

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

        // Platform authority is read from the platform administrator table, never inferred.
        Assert.True(users.Single(user => user.GetProperty("userId").GetString() == "user-platform").GetProperty("platformAdministrator").GetBoolean());
        Assert.False(users.Single(user => user.GetProperty("userId").GetString() == "user-keti").GetProperty("platformAdministrator").GetBoolean());
    }

    [Fact]
    public async Task Each_membership_lists_the_contexts_a_token_may_select_there()
    {
        var levan = (await ListUsersAsync()).Single(user => user.GetProperty("userId").GetString() == "user-levan");
        var organizations = levan.GetProperty("organizations").EnumerateArray().ToList();

        // A disabled membership is listed, marked ineligible, and offers no context at all.
        var orgB = organizations.Single(entry => entry.GetProperty("organizationId").GetString() == "org-b");
        Assert.Equal("Disabled", orgB.GetProperty("membershipStatus").GetString());
        Assert.False(orgB.GetProperty("eligibleForToken").GetBoolean());
        Assert.Empty(orgB.GetProperty("products").EnumerateArray());

        // An active one offers the administrative application and every business product the
        // organization has enabled — in org-a: hr, crm, chat and tikito, never the internal
        // access product and never the globally retired legacy one.
        var orgA = organizations.Single(entry => entry.GetProperty("organizationId").GetString() == "org-a");
        Assert.True(orgA.GetProperty("eligibleForToken").GetBoolean());
        var products = orgA.GetProperty("products").EnumerateArray().Select(entry => entry.GetString()!).ToArray();
        Assert.Equal([AccessManagement, "chat", "crm", "hr", "tikito"], products);
    }

    // ---- what a token says ------------------------------------------------------------------------

    [Fact]
    public async Task A_token_names_the_user_the_organization_and_the_product_and_nothing_about_access()
    {
        var token = await IssueAsync("user-giorgi", "org-a", "hr");

        Assert.Equal("Bearer", token.TokenType);
        Assert.NotEmpty(token.AccessToken);
        Assert.Equal(15 * 60, token.ExpiresInSeconds);
        Assert.True(token.ExpiresAtUtc > DateTimeOffset.UtcNow);
        Assert.Equal("user-giorgi", token.UserId);
        Assert.Equal("org-a", token.OrganizationId);
        Assert.Equal("hr", token.ProductId);

        var claims = Claims(token.AccessToken);
        Assert.Equal("user-giorgi", claims.GetProperty("sub").GetString());
        Assert.Equal("org-a", claims.GetProperty("org").GetString());
        Assert.Equal("hr", claims.GetProperty("productId").GetString());

        // The standard claims a validating party needs.
        foreach (var standard in new[] { "iss", "aud", "exp", "nbf", "iat", "jti" })
        {
            Assert.True(claims.TryGetProperty(standard, out _), $"Missing standard claim '{standard}'.");
        }

        // And none of the things authorization decides per request.
        foreach (var forbidden in new[] { "roles", "permissions", "groups", "assignments", "scopes", "brands" })
        {
            Assert.False(claims.TryGetProperty(forbidden, out _), $"A token must not carry '{forbidden}'.");
        }
    }

    [Fact]
    public async Task Extra_fields_in_the_request_are_ignored_not_honoured()
    {
        // Everything beyond the three selections is unknown to the contract. A caller who sends a
        // role and a permission anyway must get neither.
        var response = await _environment.Client.PostAsync(
            "/dev/token",
            new StringContent(
                """
                {
                  "userId": "user-levan",
                  "organizationId": "org-a",
                  "productId": "chat",
                  "roles": [ "administrator" ],
                  "permissions": [ "hr.employee.update" ]
                }
                """,
                Encoding.UTF8,
                "application/json"));

        response.EnsureSuccessStatusCode();

        var claims = Claims((await response.Content.ReadFromJsonAsync<DevelopmentTokenResponse>())!.AccessToken);
        Assert.False(claims.TryGetProperty("roles", out _));
        Assert.False(claims.TryGetProperty("permissions", out _));
    }

    [Fact]
    public async Task An_active_member_who_holds_no_permission_is_still_authenticated()
    {
        // Bidzina belongs to org-a and holds nothing anywhere. Authentication is not authorization.
        var token = await IssueAsync("user-bidzina", "org-a", AccessManagement);

        Assert.Equal("user-bidzina", token.UserId);
        Assert.Equal(AccessManagement, token.ProductId);
    }

    [Fact]
    public async Task A_platform_administrator_may_open_the_administrative_application_without_an_organization()
    {
        var response = await _environment.Client.PostAsJsonAsync("/dev/token", new { userId = "user-platform", productId = AccessManagement });
        response.EnsureSuccessStatusCode();

        var token = (await response.Content.ReadFromJsonAsync<DevelopmentTokenResponse>())!;
        Assert.Null(token.OrganizationId);
        Assert.False(Claims(token.AccessToken).TryGetProperty("org", out _));
    }

    // ---- what is refused ------------------------------------------------------------------------------

    public static TheoryData<string?, string?, string?, string> Refusals => new()
    {
        { "user-nobody", "org-a", "hr", "unknown_development_user" },
        { "user-ana", "org-a", "hr", "user_disabled" },
        { "user-nino", null, "hr", "missing_parameter" },
        { "user-nino", "org-a", null, "missing_parameter" },
        { null, "org-a", "hr", "missing_parameter" },
        { "user-nino", "org-nowhere", "hr", "unknown_organization" },
        { "user-nino", "org-b", "hr", "organization_not_a_member" },
        { "user-levan", "org-b", "crm", "organization_not_a_member" },
        { "user-nino", "org-a", "billing", "unknown_product" },
        { "user-nino", "org-a", "legacy", "product_inactive" },
        { "user-mariam", "org-b", "chat", "product_not_enabled_for_organization" },
        { "user-bidzina", null, AccessManagement, "missing_parameter" }
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task A_selection_the_configuration_does_not_support_gets_no_token(string? userId, string? organizationId, string? productId, string reasonCode)
    {
        var response = await _environment.Client.PostAsJsonAsync("/dev/token", new { userId, organizationId, productId });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(reasonCode, problem.GetProperty("reasonCode").GetString());
    }

    // ---- what a token is accepted as -------------------------------------------------------------

    [Fact]
    public async Task An_administrative_token_is_validated_by_the_ordinary_bearer_handler()
    {
        // The claim is that /dev/token mints a real credential rather than a convenience string.
        // The only way to show it is to let the handler that would validate a token from the
        // identity provider validate this one, at an endpoint that refuses anyone it cannot read.
        var token = await IssueAsync("user-keti", "org-a", AccessManagement);

        var response = await SendAsync(Organizations, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task A_business_product_token_is_refused_by_the_administrative_api()
    {
        // The same person, issued a token for the HR gateway. It identifies them; it was not
        // issued for the administrative application, and the API refuses it before any operation.
        var token = await IssueAsync("user-keti", "org-a", "hr");

        var response = await SendAsync(Organizations, token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_request_without_a_token_is_still_refused()
    {
        var response = await _environment.Client.GetAsync(Organizations);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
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

    private async Task<DevelopmentTokenResponse> IssueAsync(string userId, string organizationId, string productId)
    {
        var response = await _environment.Client.PostAsJsonAsync("/dev/token", new { userId, organizationId, productId });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<DevelopmentTokenResponse>())!;
    }

    private Task<HttpResponseMessage> SendAsync(string path, DevelopmentTokenResponse token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue(token.TokenType, token.AccessToken);
        return _environment.Client.SendAsync(request);
    }

    private static JsonElement Claims(string accessToken)
    {
        var payload = accessToken.Split('.')[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=');
        return JsonDocument.Parse(Convert.FromBase64String(payload)).RootElement.Clone();
    }
}
