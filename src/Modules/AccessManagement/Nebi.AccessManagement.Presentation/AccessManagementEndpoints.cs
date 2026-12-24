using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nebi.AccessManagement.Core.Application;
using Nebi.AccessManagement.Presentation.Endpoints;

namespace Nebi.AccessManagement.Presentation;

/// <summary>
/// The Access Management HTTP surface: one POST per use case, each with one JSON body.
/// </summary>
/// <remarks>
/// <para>
/// Every endpoint is <c>POST {prefix}/{feature}/{action}</c> and carries everything it needs in
/// its body — including the reads. The URL names the use case rather than a resource, which is
/// what this API is: a set of administrative operations, not a document store. Nothing is
/// addressable by path, so there is no path parameter, no query string, and one place to look
/// for an operation's input.
/// </para>
/// <para>
/// Reads are POSTs too. That costs HTTP caching, which this API does not use — an administrative
/// read of live access configuration is the last thing that should be served from a cache — and
/// buys one shape for every operation.
/// </para>
/// <para>
/// Presentation maps HTTP to use cases and back. It reads no store and makes no authorization
/// decision of its own; the use case does both, so an endpoint added without a guard cannot
/// accidentally be an unprotected one. The product and organization in a body are untrusted
/// input, resolved and authorised by the guard inside the use case; the acting administrator is
/// never read from a body at all.
/// </para>
/// </remarks>
public static class AccessManagementEndpoints
{
    /// <summary>Route prefix for every Access Management use case.</summary>
    public const string Prefix = "/api/access-management";

    /// <summary>Audit records returned when a request does not say how many it wants.</summary>
    public const int DefaultAuditPageSize = 100;

    public static IEndpointRouteBuilder MapAccessManagementEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.MapContextEndpoints();
        endpoints.MapProductEndpoints();
        endpoints.MapOrganizationEndpoints();
        endpoints.MapGroupEndpoints();
        endpoints.MapRoleEndpoints();
        endpoints.MapPermissionEndpoints();
        endpoints.MapAssignmentEndpoints();
        endpoints.MapScopeEndpoints();
        endpoints.MapUserEndpoints();
        endpoints.MapGroupMembershipEndpoints();
        endpoints.MapAuditEndpoints();
        endpoints.MapPlatformEndpoints();

        return endpoints;
    }
}

/// <summary>Turns an operation outcome into an HTTP response, and an HTTP request into a context.</summary>
internal static class EndpointSupport
{
    public const string CorrelationHeader = "X-Correlation-Id";

    /// <summary>
    /// The acting administrator, taken from the authenticated principal.
    /// </summary>
    /// <remarks>
    /// Only from claims. An actor identifier accepted from a header or the body would let any
    /// caller act as any administrator, and would make the audit trail a record of what the
    /// caller claimed rather than of who acted.
    /// </remarks>
    public static string ActorId(HttpContext context)
        => context.User.FindFirst("sub")?.Value
           ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
           ?? string.Empty;

    public static AccessContext Context(HttpContext http, string productId, string organizationId)
        => new(ActorId(http), productId, organizationId, CorrelationId(http));

    /// <summary>
    /// The organizations the authenticated identity asserts.
    /// </summary>
    /// <remarks>
    /// <para>
    /// One claim per active membership, as the identity provider issued them. This says where the
    /// identity <em>claims</em> it may act; it is never authority on its own. Every use case that
    /// reads this also checks the configuration, because a membership switched off since the
    /// token was issued is not an organization the caller may act in.
    /// </para>
    /// <para>
    /// A Platform Administrator has none of these, by design, and administers organizations
    /// through platform authority instead.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<string> AssertedOrganizationIds(HttpContext context)
        => [.. context.User.FindAll(OrganizationClaim).Select(claim => claim.Value)];

    /// <summary>The claim type the identity provider issues one of per active membership.</summary>
    public const string OrganizationClaim = "org";

    public static string? CorrelationId(HttpContext context)
        => context.Request.Headers.TryGetValue(CorrelationHeader, out var value) && value.Count == 1
            ? value[0]
            : context.TraceIdentifier;

    public static IResult ToResult<T>(OperationResult<T> result)
        => result.Succeeded ? Results.Ok(result.Value) : Problem(result);

    public static IResult ToCreated<T>(OperationResult<T> result, string location)
        => result.Succeeded ? Results.Created(location, result.Value) : Problem(result);

    public static IResult ToNoContent(OperationResult result)
        => result.Succeeded ? Results.NoContent() : Problem(result);

    /// <summary>
    /// Maps an operation error to a status code.
    /// </summary>
    /// <remarks>
    /// An unmapped code becomes 400 rather than 500: these are all refusals of a request, and
    /// reporting a refusal as a server fault would send operators looking for a bug that is not
    /// there.
    /// </remarks>
    private static IResult Problem(OperationResult result)
    {
        var status = result.ErrorCode switch
        {
            OperationErrorCodes.Unauthenticated => StatusCodes.Status401Unauthorized,
            OperationErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
            OperationErrorCodes.NotFound => StatusCodes.Status404NotFound,
            OperationErrorCodes.Conflict => StatusCodes.Status409Conflict,
            OperationErrorCodes.InvariantViolated => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        };

        return Results.Problem(
            title: TitleFor(status),
            detail: result.Message,
            statusCode: status,
            extensions: new Dictionary<string, object?> { ["errorCode"] = result.ErrorCode });
    }

    private static string TitleFor(int status) => status switch
    {
        StatusCodes.Status401Unauthorized => "Unauthorized",
        StatusCodes.Status403Forbidden => "Forbidden",
        StatusCodes.Status404NotFound => "Not Found",
        StatusCodes.Status409Conflict => "Conflict",
        _ => "Bad Request"
    };
}
