using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Nebi.Business.IntegrationTests.Fixtures;

namespace Nebi.Business.IntegrationTests.Clients;

/// <summary>
/// The HTTP surface of the application, as a scenario calls it: development identity, Access
/// Management, the platform tier, and the two Authorization endpoints a product would call.
/// </summary>
public sealed class NebiClient : IDisposable
{
    private const string AccessManagement = "/api/access-management";
    private const string Platform = "/api/platform";

    /// <summary>The application context an administrative session names.</summary>
    public const string AdministrativeContext = "access-management";

    private readonly HttpClient _http;

    public NebiClient(NebiApplication application) => _http = application.CreateClient();

    // ---- development identity ----------------------------------------------------------------

    /// <summary>A token for one user in one organization and one application context, or an exception describing the refusal.</summary>
    public async Task<string> IssueTokenAsync(string userId, string? organizationId, string productId = AdministrativeContext)
    {
        var response = await _http.PostAsJsonAsync("/dev/token", new { userId, organizationId, productId });
        var body = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Could not issue a development token for '{userId}' in '{organizationId ?? "(no organization)"}' " +
                $"for '{productId}'. HTTP {(int)response.StatusCode}: {body}");
        }

        return JsonDocument.Parse(body).RootElement.GetProperty("accessToken").GetString()!;
    }

    public Task<NebiResponse> GetDevelopmentUsersAsync() => SendAsync(HttpMethod.Get, "/dev/users", null, null);

    /// <summary>The raw token request, for scenarios that assert on the refusal or the token itself.</summary>
    public Task<NebiResponse> RequestTokenAsync(string? userId, string? organizationId, string? productId)
        => SendAsync(HttpMethod.Post, "/dev/token", null, new { userId, organizationId, productId });

    // ---- access management ---------------------------------------------------------------------

    public Task<NebiResponse> AccessAsync(
        HttpMethod method,
        string route,
        string? token,
        string query = "",
        object? body = null)
        => SendAsync(method, AccessManagement + route + Suffix(query), token, body);

    public Task<NebiResponse> AccessAsync(
        HttpMethod method,
        string route,
        string? token,
        ProductRoute context,
        object? body = null)
        => SendAsync(method, AccessManagement + "/" + context.ProductId + route + Suffix(context.Query), token, body);

    // ---- platform ------------------------------------------------------------------------------

    public Task<NebiResponse> PlatformAsync(
        HttpMethod method,
        string route,
        string? token,
        object? body = null)
        => SendAsync(method, Platform + route, token, body);

    // ---- authorization ---------------------------------------------------------------------------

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

        return new AuthorizationDecision(await PostInternalAsync("/authz/decide", body, serviceToken));
    }

    /// <summary>What a product service asks before it lists a collection.</summary>
    public async Task<ScopeResolution> ResolveScopeAsync(
        string userId,
        string organizationId,
        string productId,
        string permissionKey,
        string? serviceToken = null)
    {
        var body = new Dictionary<string, object?>
        {
            ["userId"] = userId,
            ["organizationId"] = organizationId,
            ["productId"] = productId,
            ["permissionKey"] = permissionKey
        };

        return new ScopeResolution(await PostInternalAsync("/authz/resolve-scope", body, serviceToken));
    }

    private async Task<NebiResponse> PostInternalAsync(string path, object body, string? serviceToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };

        if (serviceToken is not null)
        {
            request.Headers.Add("X-Nebi-Service-Token", serviceToken);
        }

        var response = await _http.SendAsync(request);

        return new NebiResponse(response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    // ---- plumbing --------------------------------------------------------------------------------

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

public sealed record ProductRoute(string ProductId, string Query);

/// <summary>The answer of <c>POST /authz/resolve-scope</c>, as a scenario reads it.</summary>
public sealed record ScopeResolution(NebiResponse Response)
{
    public int StatusCode => Response.StatusCode;

    public bool Allowed => Response.Json.GetProperty("allowed").GetBoolean();

    public string Reason => Response.Json.GetProperty("reason").GetString()!;

    public JsonElement? Scope
        => Response.Json.TryGetProperty("scope", out var scope) && scope.ValueKind != JsonValueKind.Null ? scope : null;

    public string? Kind => Scope?.GetProperty("kind").GetString();

    public string? Dimension => Scope?.GetProperty("dimension").GetString();

    public IReadOnlyList<string> Via => [.. Response.Json.GetProperty("via").EnumerateArray().Select(entry => entry.GetString()!)];

    public IReadOnlyList<string> Ids(string property)
        => Scope is { } scope
            ? [.. scope.GetProperty(property).EnumerateArray().Select(entry => entry.GetString()!)]
            : [];

    public bool Flag(string property) => Scope is { } scope && scope.GetProperty(property).GetBoolean();
}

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
