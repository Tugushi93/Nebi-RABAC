using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Nebi.Api.Development;
using Nebi.Api.IntegrationTests.Infrastructure;

namespace Nebi.Api.IntegrationTests.Scenarios;

/// <summary>
/// A membership change decides the next request, with the same token in hand.
/// </summary>
/// <remarks>
/// <para>
/// This runs on the Development host, with the real JWT bearer handler and no test authentication
/// scheme, because the claim being made is specifically about tokens. One token is issued at the
/// start and the same string is sent for every administrative request in the test: nothing is
/// reissued, nothing is refreshed, and the caller never signs in again.
/// </para>
/// <para>
/// That works because a token says who the caller is and the configuration says what they may do.
/// Access is not in the token, so granting and revoking it does not need a new one. A model that
/// put permissions in claims would have to wait out the token's lifetime before a revocation took
/// effect, which is exactly the property this test exists to pin down.
/// </para>
/// <para>
/// What a product does with the answer is the product's business: its own gateway exchanges the
/// caller's token for a user identifier, asks <c>POST /authz/decide</c>, and enforces the verdict.
/// Here the decision endpoint is asked directly, which is the same question the gateway asks.
/// </para>
/// </remarks>
public class GroupMembershipTakesEffectTests : IAsyncLifetime
{
    private const string CrmOperators = "grp-a-crm-operators";
    private const string Members = "/api/access-management/crm/groups";
    private const string Context = "?organizationId=org-a";

    private readonly DevelopmentIdentityTestEnvironment _environment = new();

    private string _administrator = null!;
    private string _bidzina = null!;

    public async Task InitializeAsync()
    {
        await _environment.InitializeAsync();

        _administrator = await TokenFor("user-keti");
        _bidzina = await TokenFor("user-bidzina");
    }

    public Task DisposeAsync() => _environment.DisposeAsync();

    [Fact]
    public async Task Access_is_refused_then_granted_then_refused_again_on_one_unchanged_token()
    {
        // 1. Bidzina is an active member of org-a and in no group at all, so he holds nothing.
        var before = await DecideForBidzinaAsync();

        Assert.False(before.Allowed);
        Assert.Equal("no_grant", before.Reason);

        // 2. An administrator puts him in a group that carries crm.customer.list.
        var added = await AdminAsync(
            HttpMethod.Put,
            Members + "/" + CrmOperators + "/members/user-bidzina" + Context);

        Assert.Equal(HttpStatusCode.NoContent, added.StatusCode);

        // 3. The same token, not reissued, now belongs to someone the engine allows.
        var after = await DecideForBidzinaAsync();

        Assert.True(after.Allowed);
        Assert.Equal("allowed", after.Reason);

        // 4. Removing the membership refuses it again, just as immediately. An unexpired token
        //    does not keep revoked access alive.
        var removed = await AdminAsync(
            HttpMethod.Delete,
            Members + "/" + CrmOperators + "/members/user-bidzina" + Context);

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);

        var afterRemoval = await DecideForBidzinaAsync();

        Assert.False(afterRemoval.Allowed);
        Assert.Equal("no_grant", afterRemoval.Reason);
    }

    [Fact]
    public async Task The_token_itself_never_changed()
    {
        // The claim is about the configuration deciding, not about the token carrying access.
        // If the token carried it, this string would have had to change between step 1 and 3.
        var reissued = await TokenFor("user-bidzina");

        Assert.Equal(ClaimsOf(_bidzina), ClaimsOf(reissued).Replace(JtiOf(reissued), JtiOf(_bidzina)));

        Assert.DoesNotContain("crm.customer.list", ClaimsOf(_bidzina), StringComparison.Ordinal);
        Assert.DoesNotContain(CrmOperators, ClaimsOf(_bidzina), StringComparison.Ordinal);
    }

    // ---- helpers ---------------------------------------------------------------------------------

    private async Task<string> TokenFor(string userId)
    {
        var response = await _environment.Client.PostAsJsonAsync(
            "/dev/token",
            new { userId, organizationId = "org-a", productId = "access-management" });

        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<DevelopmentTokenResponse>())!.AccessToken;
    }

    /// <summary>The question the CRM gateway would ask on Bidzina's behalf.</summary>
    private async Task<(bool Allowed, string Reason)> DecideForBidzinaAsync()
    {
        var response = await _environment.Client.PostAsJsonAsync(
            "/authz/decide",
            new
            {
                userId = "user-bidzina",
                organizationId = "org-a",
                productId = "crm",
                permissionKey = "crm.customer.list"
            });

        response.EnsureSuccessStatusCode();

        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

        return (body.GetProperty("allowed").GetBoolean(), body.GetProperty("reason").GetString()!);
    }

    private Task<HttpResponseMessage> AdminAsync(HttpMethod method, string path)
    {
        // Membership is a relationship addressed by its two ends, so there is no body to send.
        var request = new HttpRequestMessage(method, path);

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _administrator);

        return _environment.Client.SendAsync(request);
    }

    /// <summary>The token's payload, decoded without validating it: this reads, it does not trust.</summary>
    private static string ClaimsOf(string accessToken)
    {
        var payload = accessToken.Split('.')[1].Replace('-', '+').Replace('_', '/');

        payload = payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=');

        return Encoding.UTF8.GetString(Convert.FromBase64String(payload));
    }

    private static string JtiOf(string accessToken)
        => JsonDocument.Parse(ClaimsOf(accessToken)).RootElement.GetProperty("jti").GetString()!;
}
