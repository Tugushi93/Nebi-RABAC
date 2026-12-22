using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nebi.AccessManagement.Core.Application.Features.Assignments.AssignRoleToGroup;
using Nebi.AccessManagement.Core.Application.Features.Assignments.RemoveRoleFromGroup;

namespace Nebi.AccessManagement.Presentation.Endpoints;

internal static class AssignmentEndpoints
{
    public static void MapAssignmentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup(AccessManagementEndpoints.Prefix + "/assignments")
            .WithTags("Access Management / Assignments")
            .RequireAuthorization();

        group.MapPost("/assign-role", (HttpContext http, AssignRoleBody body, AssignRoleToGroupHandler handler)
                => EndpointSupport.ToCreated(
                    handler.Handle(
                        EndpointSupport.Context(http, body.ProductId, body.OrganizationId),
                        body.GroupId,
                        new AssignRoleToGroupRequest(body.RoleId, body.GrantId)),
                    AccessManagementEndpoints.Prefix + "/scopes/get"))
            .WithName("AssignRoleToGroup")
            .WithSummary("Assigns a role to a group, producing a grant.")
            .WithDescription(
                "The grant is the unit that actually gives access, and it is what scope rows attach to. " +
                "An administrator cannot assign a role to a group they belong to.")
            .Produces<GrantResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        group.MapPost("/remove-role", (HttpContext http, RemoveRoleBody body, RemoveRoleFromGroupHandler handler)
                => EndpointSupport.ToNoContent(
                    handler.Handle(
                        EndpointSupport.Context(http, body.ProductId, body.OrganizationId),
                        body.GroupId,
                        body.RoleId)))
            .WithName("RemoveRoleFromGroup")
            .WithSummary("Removes a grant and the scope rows that described it.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);
    }
}
