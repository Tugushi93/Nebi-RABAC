using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nebi.AccessManagement.Core.Application.Features.Scopes;
using Nebi.AccessManagement.Core.Application.Features.Scopes.ConfigureAssignmentScope;
using Nebi.AccessManagement.Core.Application.Features.Scopes.GetAssignmentScope;
using Nebi.AccessManagement.Core.Application.Features.Scopes.RemoveAssignmentScope;

namespace Nebi.AccessManagement.Presentation.Endpoints;

internal static class ScopeEndpoints
{
    public static void MapScopeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup(AccessManagementEndpoints.Prefix + "/scopes")
            .WithTags("Access Management / Scopes")
            .RequireAuthorization();

        group.MapGet("/{assignmentId}", (HttpContext http, string assignmentId, string productId, string organizationId, GetAssignmentScopeHandler handler)
                => EndpointSupport.ToResult(
                    handler.Handle(EndpointSupport.Context(http, productId, organizationId), assignmentId)))
            .WithName("GetAssignmentScope")
            .WithSummary("Reads the reach of one assignment.")
            .WithDescription(
                "Scope is read and written per assignment, never per role and never per user: the same role " +
                "assigned to two groups can reach two different sets of people.")
            .Produces<AssignmentScopeResponse>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        group.MapPut("/{assignmentId}", (HttpContext http, string assignmentId, string productId, string organizationId, ConfigureAssignmentScopeBody body, ConfigureAssignmentScopeHandler handler)
                => EndpointSupport.ToResult(
                    handler.Handle(
                        EndpointSupport.Context(http, productId, organizationId),
                        assignmentId,
                        new ConfigureAssignmentScopeRequest(body.Scopes))))
            .WithName("ConfigureAssignmentScope")
            .WithSummary("Replaces the reach of one assignment.")
            .WithDescription(
                "Send the complete set of scope rows. Replacing rather than appending makes a narrowing " +
                "change take effect in one commit, instead of leaving the assignment briefly reaching the " +
                "union of old and new — which is also why this is a PUT.\n\n" +
                "Only ScopedRbac products with a scope integration accept this. The six supported kinds " +
                "are Person, DirectoryGroup, EveryoneInOrganization, Self, Brand and " +
                "AllBrandsOfOrganization.")
            .Produces<AssignmentScopeResponse>()
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/{assignmentId}", (HttpContext http, string assignmentId, string productId, string organizationId, RemoveAssignmentScopeHandler handler)
                => EndpointSupport.ToNoContent(
                    handler.Handle(EndpointSupport.Context(http, productId, organizationId), assignmentId)))
            .WithName("RemoveAssignmentScope")
            .WithSummary("Removes every scope row from a assignment.")
            .WithDescription(
                "This narrows access rather than widening it: a scope-bearing permission with no row " +
                "reaches nothing and is denied with no_scope_row.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);
    }
}
