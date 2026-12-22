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
/// start and the same string is sent for every request in the test: nothing is reissued, nothing
/// is refreshed, and the caller never signs in again.
/// </para>
/// <para>
/// That works because a token says who the caller is and the configuration says what they may do.
/// Access is not in the token, so granting and revoking it does not need a new one. A model that
/// put permissions in claims would have to wait out the token's lifetime before a revocation took
/// effect, which is exactly the property this test exists to pin down.
/// </para>
/// </remarks>
public class GroupMembershipTakesEffectTests : IAsyncLifetime
{
    private const string CrmOperators = "grp-a-crm-operators";
    private const string Members = "/api/access-management/groups";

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
        var before = await CallCrmAsync();

        Assert.Equal(HttpStatusCode.Forbidden, before.StatusCode);
        Assert.Equal("no_grant", await ReasonCodeAsync(before));
        Assert.False(_environment.Forwarded);

        // 2. An administrator puts him in a group that carries crm.customer.list.
        var added = await AdminAsync(
            Members + "/add-member",
            new { productId = "crm", organizationId = "org-a", groupId = CrmOperators, userId = "user-bidzina" });

        Assert.Equal(HttpStatusCode.NoContent, added.StatusCode);

        // 3. The same token, not reissued, now reaches the product.
        var after = await CallCrmAsync();

        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        Assert.Contains("/customers", _environment.ForwardedPaths);

        // 4. Removing the membership refuses it again, just as immediately. An unexpired token
        //    does not keep revoked access alive.
        var removed = await AdminAsync(
            Members + "/remove-member",
            new { productId = "crm", organizationId = "org-a", groupId = CrmOperators, userId = "user-bidzina" });

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);

        var afterRemoval = await CallCrmAsync();

        Assert.Equal(HttpStatusCode.Forbidden, afterRemoval.StatusCode);
        Assert.Equal("no_grant", await ReasonCodeAsync(afterRemoval));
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

    [Fact]
    public async Task A_denied_request_never_reaches_the_product_before_the_grant()
    {
        var response = await CallCrmAsync();

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(_environment.ForwardedPaths);
    }

    // ---- helpers ---------------------------------------------------------------------------------

    private async Task<string> TokenFor(string userId)
    {
        var response = await _environment.Client.PostAsJsonAsync("/dev/token", new { userId });

        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<DevelopmentTokenResponse>())!.AccessToken;
    }

    private Task<HttpResponseMessage> CallCrmAsync()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/crm/customers");

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _bidzina);
        request.Headers.Add("X-Nebi-Active-Organization", "org-a");

        return _environment.Client.SendAsync(request);
    }

    private Task<HttpResponseMessage> AdminAsync(string path, object content)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _administrator);

        request.Content = JsonContent.Create(content);

        return _environment.Client.SendAsync(request);
    }

    private static async Task<string?> ReasonCodeAsync(HttpResponseMessage response)
    {
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

        return body.TryGetProperty("reasonCode", out var reasonCode) ? reasonCode.GetString() : null;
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
