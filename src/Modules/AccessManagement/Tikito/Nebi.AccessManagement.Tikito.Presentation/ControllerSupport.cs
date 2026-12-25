using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nebi.AccessManagement.MockData.Application;

namespace Nebi.AccessManagement.Tikito.Presentation;

/// <summary>
/// Turns an application outcome into an HTTP response, and an HTTP request into an actor.
/// </summary>
/// <remarks>
/// <para>
/// Everything the Tikito controller is allowed to do beyond calling a handler lives here. It is
/// deliberately a copy per module rather than a shared assembly: a product that is sold on its
/// own takes its HTTP plumbing with it, and nothing about its behaviour can be changed by editing
/// a parent it does not own.
/// </para>
/// <para>
/// The mapping from an operation error to a status code is kept identical across the modules
/// by convention and by the shared OperationErrorCodes vocabulary it maps from.
/// </para>
/// </remarks>
internal static class ControllerSupport
{
    public const string CorrelationHeader = "X-Correlation-Id";

    /// <summary>The claim type the identity provider issues one of per active membership.</summary>
    public const string OrganizationClaim = "org";

    /// <summary>
    /// The acting administrator, taken from the authenticated principal.
    /// </summary>
    /// <remarks>
    /// Only from claims. An actor identifier accepted from a header, a route or a body would let
    /// any caller act as any administrator, and would make the audit trail a record of what the
    /// caller claimed rather than of who acted.
    /// </remarks>
    public static string ActorId(this ControllerBase controller)
        => controller.User.FindFirst("sub")?.Value
           ?? controller.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
           ?? string.Empty;

    /// <summary>
    /// The organizations the authenticated identity asserts.
    /// </summary>
    /// <remarks>
    /// One claim per active membership, as the identity provider issued them. This says where the
    /// identity <em>claims</em> it may act; it is never authority on its own. Every use case that
    /// reads this also checks the configuration, because a membership switched off since the
    /// token was issued is not an organization the caller may act in.
    /// </remarks>
    public static IReadOnlyList<string> AssertedOrganizationIds(this ControllerBase controller)
        => [.. controller.User.FindAll(OrganizationClaim).Select(claim => claim.Value)];

    public static string? CorrelationId(this ControllerBase controller)
        => controller.Request.Headers.TryGetValue(CorrelationHeader, out var value) && value.Count == 1
            ? value[0]
            : controller.HttpContext.TraceIdentifier;

    public static IActionResult ToResult<T>(this ControllerBase controller, OperationResult<T> result)
        => result.Succeeded ? controller.Ok(result.Value) : controller.ToProblem(result);

    public static IActionResult ToCreated<T>(this ControllerBase controller, OperationResult<T> result, string location)
        => result.Succeeded ? controller.Created(location, result.Value) : controller.ToProblem(result);

    public static IActionResult ToNoContent(this ControllerBase controller, OperationResult result)
        => result.Succeeded ? controller.NoContent() : controller.ToProblem(result);

    /// <summary>
    /// Maps an operation error to a status code.
    /// </summary>
    /// <remarks>
    /// An unmapped code becomes 400 rather than 500: these are all refusals of a request, and
    /// reporting a refusal as a server fault would send operators looking for a bug that is not
    /// there.
    /// </remarks>
    public static IActionResult ToProblem(this ControllerBase controller, OperationResult result)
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

        return controller.Problem(status, TitleFor(status), result.Message, result.ErrorCode);
    }

    /// <summary>
    /// One ProblemDetails shape for every refusal in Access Management.
    /// </summary>
    /// <remarks>
    /// <c>errorCode</c> is the module own vocabulary and is what a client branches on; the status
    /// code is the HTTP translation of it. Both are present because they answer different
    /// questions, and a client that reads only the status cannot tell a conflict caused by an
    /// invariant from one caused by a duplicate name.
    /// </remarks>
    public static IActionResult Problem(
        this ControllerBase controller,
        int status,
        string title,
        string? detail,
        string? errorCode)
    {
        var problem = controller.ProblemDetailsFactory.CreateProblemDetails(
            controller.HttpContext,
            statusCode: status,
            title: title,
            detail: detail);

        problem.Extensions["errorCode"] = errorCode;

        return new ObjectResult(problem)
        {
            StatusCode = status,
            ContentTypes = { "application/problem+json" }
        };
    }

    public static string TitleFor(int status) => status switch
    {
        StatusCodes.Status401Unauthorized => "Unauthorized",
        StatusCodes.Status403Forbidden => "Forbidden",
        StatusCodes.Status404NotFound => "Not Found",
        StatusCodes.Status409Conflict => "Conflict",
        _ => "Bad Request"
    };
}
