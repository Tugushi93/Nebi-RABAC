using System.Text.Json.Serialization;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using Nebi.Authorization.Common.Extensions;

namespace Nebi.Authorization.Common.Errors;

/// <summary>
/// The standardized error contract. One shape for every rejection the proxy produces, so callers
/// and products can handle proxy errors without parsing prose.
/// </summary>
/// <remarks>
/// <para>
/// The body is RFC 9457 problem details plus two Nebi extensions: <c>reasonCode</c> and
/// <c>correlationId</c>. Nothing else is exposed. Exception messages, stack traces, upstream host
/// names, token contents, claim values and request bodies never appear here; they are logged
/// where operators can see them and callers cannot.
/// </para>
/// <para>
/// Status mapping is explicit and table driven. An unmapped reason code falls back to 403 rather
/// than to a success or to 500, so a new reason code added without a mapping still fails closed.
/// </para>
/// </remarks>
public static class ProblemResponseWriter
{
    private const string ContentType = "application/problem+json";

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly IReadOnlyDictionary<string, int> StatusByReasonCode =
        new Dictionary<string, int>(StringComparer.Ordinal)
        {
            // 401: the caller is not authenticated, or carries no usable identity.
            [ReasonCodes.Unauthenticated] = StatusCodes.Status401Unauthorized,
            [ReasonCodes.UserIdentifierMissing] = StatusCodes.Status401Unauthorized,

            // 404: no route of an available product serves this request.
            [ReasonCodes.RouteNotFound] = StatusCodes.Status404NotFound,
            [ReasonCodes.RouteMetadataMissing] = StatusCodes.Status404NotFound,
            [ReasonCodes.ProductUnknown] = StatusCodes.Status404NotFound,
            [ReasonCodes.ProductDisabled] = StatusCodes.Status404NotFound,

            // 400: required request context is missing or malformed.
            [ReasonCodes.OrganizationRequired] = StatusCodes.Status400BadRequest,
            [ReasonCodes.OrganizationAmbiguous] = StatusCodes.Status400BadRequest,
            [ReasonCodes.ResourceTargetMissing] = StatusCodes.Status400BadRequest,

            // 403: the request is well formed but is not permitted.
            [ReasonCodes.OrganizationNotAMember] = StatusCodes.Status403Forbidden,
            [ReasonCodes.PermissionManifestMissing] = StatusCodes.Status403Forbidden,
            [ReasonCodes.PermissionMetadataMissing] = StatusCodes.Status403Forbidden,
            [ReasonCodes.ResourceTargetNotConfigured] = StatusCodes.Status403Forbidden,
            [ReasonCodes.ResourceTargetSourceUnsupported] = StatusCodes.Status403Forbidden,
            [ReasonCodes.ScopeRequirementNotSupported] = StatusCodes.Status403Forbidden,
            [ReasonCodes.UnknownPermission] = StatusCodes.Status403Forbidden,
            [ReasonCodes.NoGrant] = StatusCodes.Status403Forbidden,
            [ReasonCodes.NotSelf] = StatusCodes.Status403Forbidden,
            [ReasonCodes.TargetMissing] = StatusCodes.Status403Forbidden,
            [ReasonCodes.NoScopeRow] = StatusCodes.Status403Forbidden,
            [ReasonCodes.TargetOutsideScope] = StatusCodes.Status403Forbidden,
            [ReasonCodes.Denied] = StatusCodes.Status403Forbidden,
            [ReasonCodes.UnknownUser] = StatusCodes.Status403Forbidden,
            [ReasonCodes.UserDisabled] = StatusCodes.Status403Forbidden,
            [ReasonCodes.UnknownOrganization] = StatusCodes.Status403Forbidden,
            [ReasonCodes.OrganizationDisabled] = StatusCodes.Status403Forbidden,
            [ReasonCodes.UnknownProductAtAuthorizationService] = StatusCodes.Status403Forbidden,
            [ReasonCodes.ProductInactive] = StatusCodes.Status403Forbidden,
            [ReasonCodes.PermissionProductMismatch] = StatusCodes.Status403Forbidden,

            // 503: no decision could be obtained. Never an allow.
            [ReasonCodes.AuthorizationServiceUnavailable] = StatusCodes.Status503ServiceUnavailable,
            [ReasonCodes.AuthorizationServiceTimeout] = StatusCodes.Status503ServiceUnavailable,
            [ReasonCodes.AuthorizationServiceRejectedRequest] = StatusCodes.Status503ServiceUnavailable,
            [ReasonCodes.AuthorizationServiceInvalidResponse] = StatusCodes.Status503ServiceUnavailable,

            // 500: an unexpected failure inside the proxy.
            [ReasonCodes.InternalError] = StatusCodes.Status500InternalServerError
        };

    public static int GetStatusCode(string reasonCode)
        => StatusByReasonCode.TryGetValue(reasonCode, out var status) ? status : StatusCodes.Status403Forbidden;

    /// <summary>
    /// The scheme a 401 challenges with. The same scheme the host authenticates bearer tokens
    /// under, named here as the HTTP auth-scheme token rather than taken from the host's
    /// authentication options, so the module does not depend on the handler package.
    /// </summary>
    private const string ChallengeScheme = "Bearer";

    /// <summary>
    /// Writes the error contract for a reason code and stops the request. Does nothing if the
    /// response has already started, which can only happen after forwarding began.
    /// </summary>
    public static async Task WriteAsync(HttpContext context, string reasonCode)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Response.HasStarted)
        {
            // Part of the upstream response is already on the wire. Rewriting it is not possible
            // and pretending otherwise would corrupt it.
            return;
        }

        var status = GetStatusCode(reasonCode);
        var correlationId = context.GetProxyRequestContext().CorrelationId;

        // Response.Clear() is deliberately not used. It drops every header set so far, including
        // the correlation identifier established at the start of the request — so the one
        // response a caller most needs to correlate, the failure, was the one that arrived
        // without the header. Nothing has been written to the body yet (HasStarted is false), so
        // the only state that has to go is the description of a body that is about to be
        // replaced.
        context.Response.ContentLength = null;
        context.Response.StatusCode = status;
        context.Response.ContentType = ContentType;

        // A 401 without a challenge is an incomplete answer: RFC 9110 requires the header, and
        // without it a client cannot tell which credential the endpoint wants. Set only when
        // absent, so an authentication handler that already challenged is not challenged twice.
        if (status == StatusCodes.Status401Unauthorized &&
            !context.Response.Headers.ContainsKey(HeaderNames.WWWAuthenticate))
        {
            context.Response.Headers.WWWAuthenticate = ChallengeScheme;
        }

        var problem = new ProxyProblemDetails
        {
            Type = "https://docs.nebi.internal/authorization-proxy/errors/" + reasonCode,
            Title = TitleFor(status),
            Status = status,
            Detail = DetailFor(status),
            ReasonCode = reasonCode,
            CorrelationId = string.IsNullOrEmpty(correlationId) ? null : correlationId
        };

        await context.Response
            .WriteAsJsonAsync(problem, SerializerOptions, ContentType, context.RequestAborted)
            .ConfigureAwait(false);
    }

    private static string TitleFor(int status) => status switch
    {
        StatusCodes.Status400BadRequest => "Bad Request",
        StatusCodes.Status401Unauthorized => "Unauthorized",
        StatusCodes.Status403Forbidden => "Forbidden",
        StatusCodes.Status404NotFound => "Not Found",
        StatusCodes.Status503ServiceUnavailable => "Service Unavailable",
        _ => "Internal Server Error"
    };

    /// <summary>
    /// Deliberately generic. The reason code carries the machine-readable detail; the prose says
    /// nothing a caller could use to map out which permissions or products exist.
    /// </summary>
    private static string DetailFor(int status) => status switch
    {
        StatusCodes.Status400BadRequest => "The request is missing context required to authorize it.",
        StatusCodes.Status401Unauthorized => "The request did not carry a valid authenticated identity.",
        StatusCodes.Status403Forbidden => "The request was not authorized.",
        StatusCodes.Status404NotFound => "No route is available for this request.",
        StatusCodes.Status503ServiceUnavailable => "The authorization decision could not be obtained.",
        _ => "The request could not be processed."
    };
}

/// <summary>RFC 9457 problem details with the two Nebi extensions.</summary>
public sealed class ProxyProblemDetails
{
    [JsonPropertyName("type")]
    public required string Type { get; init; }

    [JsonPropertyName("title")]
    public required string Title { get; init; }

    [JsonPropertyName("status")]
    public required int Status { get; init; }

    [JsonPropertyName("detail")]
    public required string Detail { get; init; }

    /// <summary>The stable reason code from <see cref="ReasonCodes"/>.</summary>
    [JsonPropertyName("reasonCode")]
    public required string ReasonCode { get; init; }

    [JsonPropertyName("correlationId")]
    public string? CorrelationId { get; init; }
}
