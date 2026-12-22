using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Nebi.Api.Development;

/// <summary>
/// The two endpoints of the Development Identity module: who exists, and a token for one of them.
/// </summary>
/// <remarks>
/// <para>
/// Both are anonymous, because the whole point of them is to be reachable before you have a
/// token. That makes reach the only control left, so both are restricted to loopback: a request
/// arriving from anywhere but this machine is refused before it is read. Combined with the
/// Development environment and the explicit <c>DevelopmentIdentity:Enabled</c> flag, an issued
/// token requires the caller to already be sitting at the machine running the application.
/// </para>
/// <para>
/// Nothing downstream is relaxed for them. A token minted here goes back through the ordinary
/// <c>Authorization: Bearer</c> header and is validated, resolved and decided exactly like any
/// other, which is what makes a request driven from the Swagger UI worth anything as a test.
/// </para>
/// </remarks>
internal static class DevelopmentIdentityEndpoints
{
    internal static IEndpointRouteBuilder MapDevelopmentIdentityEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var group = endpoints
            .MapGroup("/dev")
            .WithTags("Development / Identity");

        group.MapGet("/users", (HttpContext context, DevelopmentIdentityProvider provider) =>
            {
                if (!IsLocal(context))
                {
                    return NotLocal(context);
                }

                return Results.Ok(provider.ListUsers());
            })
            .WithName("ListDevelopmentUsers")
            .WithSummary("Lists the identities a development token can be issued for.")
            .WithDescription(
                "The users held in the access configuration, each with the organization memberships " +
                "recorded for them. This is the same configuration the authorization engine evaluates, " +
                "read through its public contract, so there is no second list to fall out of step with " +
                "it.\n\n" +
                "`assertedByToken` marks the memberships a token would carry. A disabled membership is " +
                "not one of them. Use an asserted organization as the `X-Nebi-Active-Organization` " +
                "header on the proxy routes.\n\n" +
                "Development only, and only when `DevelopmentIdentity:Enabled` is set. Loopback only.")
            .Produces<IReadOnlyList<DevelopmentUserResponse>>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .AllowAnonymous();

        group.MapPost("/token", (
                HttpContext context,
                DevelopmentTokenRequest request,
                DevelopmentIdentityProvider provider) =>
            {
                if (!IsLocal(context))
                {
                    return NotLocal(context);
                }

                var result = provider.Issue(request?.UserId);

                if (result.Token is { } token)
                {
                    return Results.Ok(token);
                }

                return Problem(
                    context,
                    result.Title!,
                    result.Detail!,
                    result.SigningKeyMissing
                        ? StatusCodes.Status503ServiceUnavailable
                        : StatusCodes.Status400BadRequest,
                    result.SigningKeyMissing ? "development_signing_key_missing" : "unknown_development_user");
            })
            .WithName("CreateDevelopmentToken")
            .WithSummary("Issues a signed development JWT for a seeded user.")
            .WithDescription(
                "Start here. Paste the returned `accessToken` into the Authorize button at the top of " +
                "this page, then call any other endpoint.\n\n" +
                "The request carries a user identifier and nothing else. Claims, roles, permissions and " +
                "organization memberships are read from the access configuration, never accepted from " +
                "the caller, so a token cannot assert more than the configuration already says about " +
                "that user. Call `GET /dev/users` to see what that is.\n\n" +
                "This is not an authentication bypass: the result is an ordinary signed JWT whose " +
                "issuer, audience, lifetime and signature are validated exactly as strictly as a token " +
                "from the identity provider. Only the signing key differs, and the application refuses " +
                "to start with one configured outside Development.")
            .Produces<DevelopmentTokenResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .AllowAnonymous();

        return endpoints;
    }

    /// <summary>
    /// True only for a peer on this machine.
    /// </summary>
    /// <remarks>
    /// A null remote address means there is no network peer at all — the request came through an
    /// in-process server — which is as local as a request gets. An IPv4 address arriving over a
    /// dual-stack socket is mapped, so <c>::ffff:127.0.0.1</c> has to be unwrapped before it can
    /// be recognised as loopback.
    /// </remarks>
    private static bool IsLocal(HttpContext context) => IsLocalAddress(context.Connection.RemoteIpAddress);

    /// <inheritdoc cref="IsLocal"/>
    internal static bool IsLocalAddress(IPAddress? remoteAddress)
    {
        if (remoteAddress is null)
        {
            return true;
        }

        if (IPAddress.IsLoopback(remoteAddress))
        {
            return true;
        }

        return remoteAddress.IsIPv4MappedToIPv6 && IPAddress.IsLoopback(remoteAddress.MapToIPv4());
    }

    private static IResult NotLocal(HttpContext context) => Problem(
        context,
        "Development identity endpoints are reachable from this machine only.",
        "They are unauthenticated, so reach is the only control over them. Call them from the host " +
        "running the application.",
        StatusCodes.Status403Forbidden,
        "not_loopback");

    /// <summary>Same problem shape as the rest of the application: RFC 9457 with a reason code.</summary>
    private static IResult Problem(
        HttpContext context,
        string title,
        string detail,
        int statusCode,
        string reasonCode)
        => Results.Problem(
            title: title,
            detail: detail,
            statusCode: statusCode,
            extensions: new Dictionary<string, object?>
            {
                ["reasonCode"] = reasonCode,
                ["correlationId"] = context.TraceIdentifier
            });
}
