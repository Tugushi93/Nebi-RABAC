using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nebi.AccessManagement.Core.Application.Features.Scopes;
using Nebi.AccessManagement.Core.Application.Features.Scopes.ConfigureGrantScope;
using Nebi.AccessManagement.Core.Application.Features.Scopes.GetGrantScope;
using Nebi.AccessManagement.Core.Application.Features.Scopes.RemoveGrantScope;

namespace Nebi.AccessManagement.Presentation.Endpoints;

internal static class ScopeEndpoints
{
    public static void MapScopeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup(AccessManagementEndpoints.Prefix + "/scopes")
            .WithTags("Access Management / Scopes")
            .RequireAuthorization();

        group.MapPost("/get", (HttpContext http, GetGrantScopeBody body, GetGrantScopeHandler handler)
                => EndpointSupport.ToResult(
                    handler.Handle(EndpointSupport.Context(http, body.ProductId, body.OrganizationId), body.GrantId)))
            .WithName("GetGrantScope")
            .WithSummary("Reads the reach of one grant.")
            .WithDescription(
                "Scope is read and written per grant, never per role and never per user: the same role " +
                "assigned to two groups can reach two different sets of people.")
            .Produces<GrantScopeResponse>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/configure", (HttpContext http, ConfigureGrantScopeBody body, ConfigureGrantScopeHandler handler)
                => EndpointSupport.ToResult(
                    handler.Handle(
                        EndpointSupport.Context(http, body.ProductId, body.OrganizationId),
                        body.GrantId,
                        new ConfigureGrantScopeRequest(body.Scopes))))
            .WithName("ConfigureGrantScope")
            .WithSummary("Replaces the reach of one grant.")
            .WithDescription(
                "Send the complete set of scope rows. Replacing rather than appending makes a narrowing " +
                "change take effect in one commit, instead of leaving the grant briefly reaching the " +
                "union of old and new. Only ScopedRbac products with a scope integration accept this.")
            .Produces<GrantScopeResponse>()
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/remove", (HttpContext http, RemoveGrantScopeBody body, RemoveGrantScopeHandler handler)
                => EndpointSupport.ToNoContent(
                    handler.Handle(EndpointSupport.Context(http, body.ProductId, body.OrganizationId), body.GrantId)))
            .WithName("RemoveGrantScope")
            .WithSummary("Removes every scope row from a grant.")
            .WithDescription(
                "This narrows access rather than widening it: a scope-bearing permission with no row " +
                "reaches nothing and is denied with no_scope_row.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);
    }
}
