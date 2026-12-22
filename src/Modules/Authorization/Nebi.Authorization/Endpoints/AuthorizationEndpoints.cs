using System.Text.Json.Serialization;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nebi.Authorization.Features.Decide;

namespace Nebi.Authorization.Endpoints;

/// <summary>
/// The decision request, as the Authorization Proxy sends it.
/// </summary>
/// <remarks>
/// This mirrors the proxy's own request type field for field. The two are deliberately not
/// shared: the proxy and this service are separate deployables that talk over HTTP, and a shared
/// assembly would hide the moment their contracts diverge behind a compile that still succeeds.
/// </remarks>
public sealed class DecisionRequest
{
    /// <example>user-nino</example>
    [JsonPropertyName("userId")]
    public string? UserId { get; init; }

    /// <example>org-a</example>
    [JsonPropertyName("organizationId")]
    public string? OrganizationId { get; init; }

    /// <example>hr</example>
    [JsonPropertyName("productId")]
    public string? ProductId { get; init; }

    /// <example>hr.employee.update</example>
    [JsonPropertyName("permissionKey")]
    public string? PermissionKey { get; init; }

    /// <example>0HNQVA05G1AU2:00000001</example>
    [JsonPropertyName("correlationId")]
    public string? CorrelationId { get; init; }

    /// <summary>Absent for permissions that declare no scope requirement.</summary>
    [JsonPropertyName("target")]
    public DecisionTarget? Target { get; init; }
}

public sealed class DecisionTarget
{
    /// <summary>The scope dimension: Person or Brand.</summary>
    /// <example>Person</example>
    [JsonPropertyName("type")]
    public string? Type { get; init; }

    /// <example>emp-a-finance-1</example>
    [JsonPropertyName("id")]
    public string? Id { get; init; }
}

/// <summary>
/// The decision response. <c>allowed</c>, <c>reason</c> and <c>correlationId</c> are the fields
/// the proxy reads; <c>via</c> is additional diagnostic detail the proxy ignores.
/// </summary>
public sealed class DecisionResponse
{
    [JsonPropertyName("allowed")]
    public required bool Allowed { get; init; }

    /// <example>target_outside_scope</example>
    [JsonPropertyName("reason")]
    public required string Reason { get; init; }

    [JsonPropertyName("correlationId")]
    public string? CorrelationId { get; init; }

    /// <summary>The grants an Allow came through, or the grants considered for a scope denial.</summary>
    [JsonPropertyName("via")]
    public IReadOnlyList<string> Via { get; init; } = [];
}

/// <summary>
/// The service trust boundary for the internal decision endpoint.
/// </summary>
/// <remarks>
/// The decision endpoint is for the Authorization Proxy, not for end users. It takes a user
/// identifier as data and answers questions about it, so anything that can call it can ask what
/// any user is allowed to do. It must therefore be reachable only by the proxy: restricted at the
/// network, and authenticated as a peer.
/// </remarks>
public sealed class AuthorizationEndpointOptions
{
    public const string SectionName = "AuthorizationApi";

    public string ServiceTokenHeaderName { get; set; } = "X-Nebi-Service-Token";

    /// <summary>
    /// When set, a request must present this exact value. Unset by default so a developer can run
    /// the services without configuring anything; a deployed environment must set it.
    /// </summary>
    public string? RequiredServiceToken { get; set; }
}

public static class AuthorizationEndpoints
{
    /// <summary>Maps the decision endpoint at the path the proxy's client is configured with.</summary>
    public static IEndpointRouteBuilder MapAuthorizationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var group = endpoints
            .MapGroup("/authz")
            .WithTags("Authorization / Decisions");

        group.MapPost("/decide", Decide)
            .WithName("Decide")
            .WithSummary("Decides one authorization request.")
            .WithDescription(
                "Internal service-to-service endpoint, called by the Authorization Proxy. It is not a " +
                "user-facing API: it takes a user identifier as data, so anything able to call it can ask " +
                "what any user may do. Deployments must restrict it to the proxy at the network level and " +
                "require the service token configured in AuthorizationApi:RequiredServiceToken.")
            .Produces<DecisionResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .AllowAnonymous();

        return endpoints;
    }

    private static Results<Ok<DecisionResponse>, ProblemHttpResult, StatusCodeHttpResult> Decide(
        DecisionRequest request,
        HttpContext context,
        IAuthorizationDecisionService decisions,
        IOptions<AuthorizationEndpointOptions> options,
        ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("Nebi.Authorization.Endpoints.Decide");

        if (!IsServiceTokenValid(context, options.Value))
        {
            // The proxy treats any non-success as a dependency failure and fails closed, so a
            // rejected service credential surfaces to the caller as 503 rather than as a denial.
            return TypedResults.StatusCode(StatusCodes.Status401Unauthorized);
        }

        if (IsIncomplete(request))
        {
            // A malformed request is not a decision. Answering 400 keeps it out of the allow and
            // deny vocabulary entirely.
            return TypedResults.Problem(
                title: "Incomplete decision request.",
                detail: "userId, organizationId, productId and permissionKey are all required.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var result = decisions.Decide(new AuthorizationDecisionInput
        {
            UserId = request.UserId!,
            OrganizationId = request.OrganizationId!,
            ProductId = request.ProductId!,
            PermissionKey = request.PermissionKey!,
            TargetType = request.Target?.Type,
            TargetId = request.Target?.Id
        });

        logger.LogInformation(
            "Decision {Allowed} for user {UserId} in {OrganizationId}/{ProductId} on {PermissionKey} " +
            "(target {TargetType}:{TargetId}). Reason: {Reason}. Via: {Via}. CorrelationId: {CorrelationId}.",
            result.Allowed,
            request.UserId,
            request.OrganizationId,
            request.ProductId,
            request.PermissionKey,
            request.Target?.Type,
            request.Target?.Id,
            result.Reason,
            string.Join(",", result.Via),
            request.CorrelationId);

        return TypedResults.Ok(new DecisionResponse
        {
            Allowed = result.Allowed,
            Reason = result.Reason,
            CorrelationId = request.CorrelationId,
            Via = result.Via
        });
    }

    private static bool IsIncomplete(DecisionRequest request)
        => string.IsNullOrWhiteSpace(request.UserId) ||
           string.IsNullOrWhiteSpace(request.OrganizationId) ||
           string.IsNullOrWhiteSpace(request.ProductId) ||
           string.IsNullOrWhiteSpace(request.PermissionKey);

    private static bool IsServiceTokenValid(HttpContext context, AuthorizationEndpointOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.RequiredServiceToken))
        {
            return true;
        }

        var presented = context.Request.Headers[options.ServiceTokenHeaderName].ToString();

        return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(presented),
            Encoding.UTF8.GetBytes(options.RequiredServiceToken));
    }
}
