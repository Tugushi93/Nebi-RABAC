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
/// The decision request, as a product gateway sends it.
/// </summary>
/// <remarks>
/// This mirrors a gateway own request type field for field. The two are deliberately not
/// shared: a product gateway and this service are separate deployables that talk over HTTP, and a
/// shared assembly would hide the moment their contracts diverge behind a compile that succeeds.
/// </remarks>
public sealed class DecisionRequest
{
    /// <example>user-giorgi</example>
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
/// a gateway reads; <c>via</c> is additional diagnostic detail a gateway ignores.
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

    /// <summary>The assignments an Allow came through, or the assignments considered for a scope denial.</summary>
    [JsonPropertyName("via")]
    public IReadOnlyList<string> Via { get; init; } = [];
}

/// <summary>
/// The scope resolution request: the same context as a decision, without a target.
/// </summary>
/// <remarks>
/// A product service sends this before it lists a collection, and applies the answer to its own
/// query. Nothing about the collection itself is sent or returned.
/// </remarks>
public sealed class ScopeResolutionRequest
{
    /// <example>user-giorgi</example>
    [JsonPropertyName("userId")]
    public string? UserId { get; init; }

    /// <example>org-a</example>
    [JsonPropertyName("organizationId")]
    public string? OrganizationId { get; init; }

    /// <example>hr</example>
    [JsonPropertyName("productId")]
    public string? ProductId { get; init; }

    /// <example>hr.employee.list</example>
    [JsonPropertyName("permissionKey")]
    public string? PermissionKey { get; init; }

    [JsonPropertyName("correlationId")]
    public string? CorrelationId { get; init; }
}

/// <summary>
/// The scope resolution response.
/// </summary>
/// <remarks>
/// <c>allowed=false</c> means the permission cannot be exercised here at all and <c>scope</c> is
/// absent. <c>allowed=true</c> comes with a scope of one of three kinds: <c>Unscoped</c> (no
/// dimension — the whole collection), <c>Restricted</c> (exactly the listed identifiers, possibly
/// none) or <c>Unrestricted</c> (an explicit everyone / all-brands row).
/// </remarks>
public sealed class ScopeResolutionResponse
{
    [JsonPropertyName("allowed")]
    public required bool Allowed { get; init; }

    /// <example>allowed</example>
    [JsonPropertyName("reason")]
    public required string Reason { get; init; }

    [JsonPropertyName("correlationId")]
    public string? CorrelationId { get; init; }

    [JsonPropertyName("scope")]
    public ResolvedScopeResponse? Scope { get; init; }

    /// <summary>The assignments the reach was collected from.</summary>
    [JsonPropertyName("via")]
    public IReadOnlyList<string> Via { get; init; } = [];
}

public sealed class ResolvedScopeResponse
{
    /// <example>Person</example>
    [JsonPropertyName("dimension")]
    public required string Dimension { get; init; }

    /// <summary>Unscoped, Restricted or Unrestricted.</summary>
    /// <example>Restricted</example>
    [JsonPropertyName("kind")]
    public required string Kind { get; init; }

    /// <summary>Person dimension: explicitly named employees, plus the caller's own records for a Self row.</summary>
    [JsonPropertyName("personIds")]
    public IReadOnlyList<string> PersonIds { get; init; } = [];

    /// <summary>Person dimension: the prepared directory groups in reach. The directory says who is in each.</summary>
    [JsonPropertyName("directoryGroupIds")]
    public IReadOnlyList<string> DirectoryGroupIds { get; init; } = [];

    /// <summary>Person dimension: an explicit EveryoneInOrganization row was found.</summary>
    [JsonPropertyName("everyoneInOrganization")]
    public bool EveryoneInOrganization { get; init; }

    /// <summary>Brand dimension: the brands in reach that are currently available in this product.</summary>
    [JsonPropertyName("brandIds")]
    public IReadOnlyList<string> BrandIds { get; init; } = [];

    /// <summary>Brand dimension: an explicit AllBrandsOfOrganization row was found.</summary>
    [JsonPropertyName("allBrandsOfOrganization")]
    public bool AllBrandsOfOrganization { get; init; }
}

/// <summary>
/// The service trust boundary for the internal decision endpoints.
/// </summary>
/// <remarks>
/// The decision endpoints are for product gateways and product services, not for end users.
/// They take a user identifier as data and answer questions about it, so anything that can call
/// them can ask what any user is allowed to do. They must therefore be reachable only by those
/// services: restricted at the network, and authenticated as a peer.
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
    /// <summary>Maps the decision endpoints at the paths a gateway client is configured with.</summary>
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
                "Internal service-to-service endpoint, called by each product gateway. It is not a " +
                "user-facing API: it takes a user identifier as data, so anything able to call it can ask " +
                "what any user may do. Deployments must restrict it to those gateways at the network level " +
                "and require the service token configured in AuthorizationApi:RequiredServiceToken.\n\n" +
                "`userId`, `organizationId` and `productId` are the identity and business context the " +
                "gateway read from the caller's JWT (`sub`, `org`, `productId`). `permissionKey` is the key " +
                "the gateway resolved from its own endpoint metadata. `target` is required only when the " +
                "permission declares a scope dimension (Person or Brand), and is resolved by the product " +
                "from its own data. Groups, roles, assignments and scopes are never sent: the engine " +
                "resolves them from the current configuration on every call.")
            .Produces<DecisionResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .AllowAnonymous();

        group.MapPost("/resolve-scope", ResolveScope)
            .WithName("ResolveScope")
            .WithSummary("Resolves the resource scope a user may exercise one permission over.")
            .WithDescription(
                "Internal service-to-service endpoint for collection endpoints. The same context as " +
                "`/decide` without a target; the answer describes the reach — directory groups, persons, " +
                "brands, or the whole organization — collected only from assignments that carry the " +
                "permission. Applying it to a query is the product service's responsibility; this service " +
                "holds no product data and filters nothing.\n\n" +
                "`allowed=false` means the permission cannot be exercised here at all. `allowed=true` " +
                "comes with `scope.kind`: `Unscoped` (no dimension — the whole collection), `Restricted` " +
                "(exactly the listed identifiers, possibly none) or `Unrestricted` (an explicit " +
                "EveryoneInOrganization or AllBrandsOfOrganization row). A missing reach is a refusal, " +
                "never an unrestricted answer.")
            .Produces<ScopeResolutionResponse>(StatusCodes.Status200OK)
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
            // A gateway is expected to treat any non-success as a dependency failure and fail
            // closed, so a rejected service credential is never mistaken for a denial.
            return TypedResults.StatusCode(StatusCodes.Status401Unauthorized);
        }

        if (IsIncomplete(request.UserId, request.OrganizationId, request.ProductId, request.PermissionKey))
        {
            // A malformed request is not a decision. Answering 400 keeps it out of the allow and
            // deny vocabulary entirely.
            return Incomplete();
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

    private static Results<Ok<ScopeResolutionResponse>, ProblemHttpResult, StatusCodeHttpResult> ResolveScope(
        ScopeResolutionRequest request,
        HttpContext context,
        IAuthorizationDecisionService decisions,
        IOptions<AuthorizationEndpointOptions> options,
        ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("Nebi.Authorization.Endpoints.ResolveScope");

        if (!IsServiceTokenValid(context, options.Value))
        {
            return TypedResults.StatusCode(StatusCodes.Status401Unauthorized);
        }

        if (IsIncomplete(request.UserId, request.OrganizationId, request.ProductId, request.PermissionKey))
        {
            return Incomplete();
        }

        var result = decisions.ResolveScope(new ScopeResolutionInput
        {
            UserId = request.UserId!,
            OrganizationId = request.OrganizationId!,
            ProductId = request.ProductId!,
            PermissionKey = request.PermissionKey!
        });

        logger.LogInformation(
            "Scope {Allowed} for user {UserId} in {OrganizationId}/{ProductId} on {PermissionKey}. " +
            "Reason: {Reason}. Kind: {Kind}. Via: {Via}. CorrelationId: {CorrelationId}.",
            result.Allowed,
            request.UserId,
            request.OrganizationId,
            request.ProductId,
            request.PermissionKey,
            result.Reason,
            result.Scope?.Kind,
            string.Join(",", result.Via),
            request.CorrelationId);

        return TypedResults.Ok(new ScopeResolutionResponse
        {
            Allowed = result.Allowed,
            Reason = result.Reason,
            CorrelationId = request.CorrelationId,
            Via = result.Via,
            Scope = result.Scope is null
                ? null
                : new ResolvedScopeResponse
                {
                    Dimension = result.Scope.Dimension,
                    Kind = result.Scope.Kind,
                    PersonIds = result.Scope.PersonIds,
                    DirectoryGroupIds = result.Scope.DirectoryGroupIds,
                    EveryoneInOrganization = result.Scope.EveryoneInOrganization,
                    BrandIds = result.Scope.BrandIds,
                    AllBrandsOfOrganization = result.Scope.AllBrandsOfOrganization
                }
        });
    }

    private static ProblemHttpResult Incomplete()
        => TypedResults.Problem(
            title: "Incomplete authorization request.",
            detail: "userId, organizationId, productId and permissionKey are all required.",
            statusCode: StatusCodes.Status400BadRequest);

    private static bool IsIncomplete(string? userId, string? organizationId, string? productId, string? permissionKey)
        => string.IsNullOrWhiteSpace(userId) ||
           string.IsNullOrWhiteSpace(organizationId) ||
           string.IsNullOrWhiteSpace(productId) ||
           string.IsNullOrWhiteSpace(permissionKey);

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
