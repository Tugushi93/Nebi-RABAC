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

        group.MapGet("/{grantId}", (HttpContext http, string grantId, string productId, string organizationId, GetGrantScopeHandler handler)
                => EndpointSupport.ToResult(
                    handler.Handle(EndpointSupport.Context(http, productId, organizationId), grantId)))
            .WithName("GetGrantScope")
            .WithSummary("Reads the reach of one grant.")
            .WithDescription(
                "Scope is read and written per grant, never per role and never per user: the same role " +
                "assigned to two groups can reach two different sets of people.")
            .Produces<GrantScopeResponse>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        group.MapPut("/{grantId}", (HttpContext http, string grantId, string productId, string organizationId, ConfigureGrantScopeBody body, ConfigureGrantScopeHandler handler)
                => EndpointSupport.ToResult(
                    handler.Handle(
                        EndpointSupport.Context(http, productId, organizationId),
                        grantId,
                        new ConfigureGrantScopeRequest(body.Scopes))))
            .WithName("ConfigureGrantScope")
            .WithSummary("Replaces the reach of one grant.")
            .WithDescription(
                "Send the complete set of scope rows. Replacing rather than appending makes a narrowing " +
                "change take effect in one commit, instead of leaving the grant briefly reaching the " +
                "union of old and new — which is also why this is a PUT.\n\n" +
                "Only ScopedRbac products with a scope integration accept this. The six supported kinds " +
                "are Person, DirectoryGroup, EveryoneInOrganization, Self, Brand and " +
                "AllBrandsOfOrganization.")
            .Produces<GrantScopeResponse>()
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/{grantId}", (HttpContext http, string grantId, string productId, string organizationId, RemoveGrantScopeHandler handler)
                => EndpointSupport.ToNoContent(
                    handler.Handle(EndpointSupport.Context(http, productId, organizationId), grantId)))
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
