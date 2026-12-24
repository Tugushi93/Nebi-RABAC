using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Nebi.Business.IntegrationTests.Fixtures;

namespace Nebi.Business.IntegrationTests.Clients;

/// <summary>
/// The HTTP surface of Nebi, as the three kinds of caller see it.
/// </summary>
/// <remarks>
/// <para>
/// Three callers, three credentials, deliberately kept apart because confusing them is the exact
/// mistake the authorization model exists to prevent:
/// </para>
/// <list type="bullet">
/// <item><b>Development Identity</b> mints a real signed JWT. No credential.</item>
/// <item><b>Access Management and Platform</b> are administrative APIs. Bearer token, and the
/// context in the query string.</item>
/// <item><b>Authorization</b> is service-to-service. No user token at all: the user it asks about
/// is data in the body.</item>
/// </list>
/// </remarks>
public sealed class NebiClient : IDisposable
{
    private const string AccessManagement = "/api/access-management";
    private const string Platform = "/api/platform";

    private readonly HttpClient _http;

    public NebiClient(NebiApplication application) => _http = application.CreateClient();

    // ---- development identity ----------------------------------------------------------------

    /// <summary>
    /// Mints a real token for a seeded user through <c>POST /dev/token</c>.
    /// </summary>
    /// <remarks>
    /// The module reads the user's memberships from the access configuration and asserts nothing
    /// else, so a token cannot say more than the configuration already says. The same JWT bearer
    /// handler that would validate a token from the identity provider validates this one.
    /// </remarks>
    public async Task<string> IssueTokenAsync(string userId)
    {
        var response = await _http.PostAsJsonAsync("/dev/token", new { userId });
        var body = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Could not issue a development token for '{userId}'. HTTP {(int)response.StatusCode}: {body}");
        }

        return JsonDocument.Parse(body).RootElement.GetProperty("accessToken").GetString()!;
    }

    public Task<NebiResponse> GetDevelopmentUsersAsync() => SendAsync(HttpMethod.Get, "/dev/users", null, null);

    /// <summary>Asks for a token without going through the helper, so a failure can be asserted.</summary>
    public Task<NebiResponse> RequestTokenAsync(string userId)
        => SendAsync(HttpMethod.Post, "/dev/token", null, new { userId });

    // ---- access management ---------------------------------------------------------------------

    /// <summary>
    /// A cross-product Access Management call.
    /// </summary>
    /// <param name="route">
    /// The path under <c>/api/access-management</c>, such as "/context" or "/products". Only the
    /// routes that belong to no single product go through this overload.
    /// </param>
    public Task<NebiResponse> AccessAsync(
        HttpMethod method,
        string route,
        string? token,
        string query = "",
        object? body = null)
        => SendAsync(method, AccessManagement + route + Suffix(query), token, body);

    /// <summary>
    /// A product-scoped Access Management call.
    /// </summary>
    /// <param name="route">The path under the product prefix, such as "/groups/grp-x".</param>
    /// <param name="context">
    /// Which product and organization. The product goes in the path and the organization in the
    /// query, which is the contract the API states: a caller chooses the product by choosing the
    /// route, and there is no request field that could name a different one.
    /// </param>
    public Task<NebiResponse> AccessAsync(
        HttpMethod method,
        string route,
        string? token,
        ProductRoute context,
        object? body = null)
        => SendAsync(method, AccessManagement + "/" + context.ProductId + route + Suffix(context.Query), token, body);

    // ---- platform ------------------------------------------------------------------------------

    /// <summary>A platform administration call. Requires platform authority, not an access.* key.</summary>
    public Task<NebiResponse> PlatformAsync(
        HttpMethod method,
        string route,
        string? token,
        object? body = null)
        => SendAsync(method, Platform + route, token, body);

    // ---- authorization ---------------------------------------------------------------------------

    /// <summary>
    /// Asks <c>POST /authz/decide</c> exactly as a product gateway does.
    /// </summary>
    /// <remarks>
    /// No bearer token: this is service-to-service, and the subject is <paramref name="userId"/>
    /// in the body. A 200 means the service answered, never that the answer was yes.
    /// </remarks>
    public async Task<AuthorizationDecision> DecideAsync(
        string userId,
        string organizationId,
        string productId,
        string permissionKey,
        string? targetType = null,
        string? targetId = null,
        string? correlationId = null,
        string? serviceToken = null)
    {
        var body = new Dictionary<string, object?>
        {
            ["userId"] = userId,
            ["organizationId"] = organizationId,
            ["productId"] = productId,
            ["permissionKey"] = permissionKey
        };

        if (correlationId is not null)
        {
            body["correlationId"] = correlationId;
        }

        if (targetId is not null)
        {
            body["target"] = new { type = targetType, id = targetId };
        }

        var request = new HttpRequestMessage(HttpMethod.Post, "/authz/decide")
        {
            Content = JsonContent.Create(body)
        };

        if (serviceToken is not null)
        {
            request.Headers.Add("X-Nebi-Service-Token", serviceToken);
        }

        var response = await _http.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();

        return new AuthorizationDecision(new NebiResponse(response.StatusCode, text));
    }

    // ---- plumbing --------------------------------------------------------------------------------

    /// <summary>The product and organization an administrative call runs in.</summary>
    /// <remarks>
    /// The product used to be a query parameter alongside the organization. It is now the route
    /// prefix, so the two live in different halves of the URL and this is what keeps the step
    /// definitions from having to know which is which.
    /// </remarks>
    public static ProductRoute Context(string productId, string organizationId, string? extra = null)
        => new(
            productId,
            $"organizationId={Uri.EscapeDataString(organizationId)}" +
            (extra is null ? string.Empty : "&" + extra));

    private static string Suffix(string query) => query.Length > 0 ? "?" + query : string.Empty;

    private async Task<NebiResponse> SendAsync(HttpMethod method, string path, string? token, object? body)
    {
        var request = new HttpRequestMessage(method, path);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        var response = await _http.SendAsync(request);

        return new NebiResponse(response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    public void Dispose() => _http.Dispose();
}

/// <summary>Which product a call is addressed to, and what else travels in the query.</summary>
/// <param name="ProductId">Becomes the route prefix: <c>/api/access-management/{ProductId}/...</c>.</param>
public sealed record ProductRoute(string ProductId, string Query);

/// <summary>
/// One answer from the decision endpoint.
/// </summary>
/// <remarks>
/// <see cref="Allowed"/> is read from the body and never inferred from the status code. A 200
/// means the question was answerable; 400 means it was not a question at all; 401 means the
/// service credential was refused — and a gateway must read the last two as dependency failures
/// rather than as denials.
/// </remarks>
public sealed class AuthorizationDecision
{
    public AuthorizationDecision(NebiResponse response)
    {
        Response = response;
        Via = [];

        if (!response.IsSuccess)
        {
            // Not a verdict at all, and nothing is assumed from it. Reading a transport failure
            // as "denied" is how a broken dependency turns into a silent security decision.
            ContractError = $"the service answered HTTP {response.StatusCode}, which is not a decision";
            return;
        }

        if (string.IsNullOrWhiteSpace(response.Body))
        {
            ContractError = "the response body was empty";
            return;
        }

        JsonElement root;

        try
        {
            root = response.Json;
        }
        catch (JsonException exception)
        {
            ContractError = $"the response body was not valid JSON ({exception.Message})";
            return;
        }

        if (root.ValueKind != JsonValueKind.Object)
        {
            ContractError = $"the response body was a JSON {root.ValueKind}, not an object";
            return;
        }

        if (!root.TryGetProperty("allowed", out var allowed))
        {
            ContractError = "the response carried no 'allowed' property";
            return;
        }

        // Strictly a JSON boolean: "true", 1 and null are all contract violations, and coercing
        // any of them would let a malformed response read as a definite answer.
        if (allowed.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            ContractError = $"'allowed' was a JSON {allowed.ValueKind}, not a boolean";
            return;
        }

        Allowed = allowed.GetBoolean();

        if (!root.TryGetProperty("reason", out var reason) ||
            reason.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(reason.GetString()))
        {
            ContractError = "the response carried no non-empty 'reason'";
            return;
        }

        Reason = reason.GetString();

        if (root.TryGetProperty("via", out var via))
        {
            if (via.ValueKind != JsonValueKind.Array ||
                via.EnumerateArray().Any(entry => entry.ValueKind != JsonValueKind.String))
            {
                ContractError = "'via' was present but was not an array of strings";
                return;
            }

            Via = [.. via.EnumerateArray().Select(entry => entry.GetString()!)];
        }

        CorrelationId = root.TryGetProperty("correlationId", out var id) ? id.GetString() : null;
        IsVerdict = true;
    }

    /// <summary>True only when the service answered a complete, well-formed verdict.</summary>
    public bool IsVerdict { get; }

    /// <summary>Why the answer was not a usable verdict, when it was not one.</summary>
    public string? ContractError { get; }

    public NebiResponse Response { get; }

    public bool Allowed { get; }

    public string? Reason { get; }

    public string? CorrelationId { get; }

    public IReadOnlyList<string> Via { get; }

    public string Describe()
        => IsVerdict
            ? $"allowed={Allowed}, reason={Reason}, via=[{string.Join(", ", Via)}]"
            : $"no usable verdict — {ContractError}. {Response.Describe()}";
}
