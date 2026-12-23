using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nebi.AccessManagement.Core.Application.Features.Assignments.AssignRoleToGroup;
using Nebi.AccessManagement.Core.Application.Features.Assignments.RemoveRoleFromGroup;

namespace Nebi.AccessManagement.Presentation.Endpoints;

/// <summary>
/// Assigning a role to a group, which produces a grant.
/// </summary>
/// <remarks>
/// The grant is the unit that actually gives access, and it is what scope rows attach to. It is a
/// relationship between a group and a role, so it is addressed by both ends —
/// <c>/groups/{groupId}/roles/{roleId}</c> — and configured with <c>PUT</c>.
/// </remarks>
internal static class AssignmentEndpoints
{
    public static void MapAssignmentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup(AccessManagementEndpoints.Prefix + "/groups")
            .WithTags("Access Management / Assignments")
            .RequireAuthorization();

        group.MapPut("/{groupId}/roles/{roleId}", (HttpContext http, string groupId, string roleId, string productId, string organizationId, string? grantId, AssignRoleToGroupHandler handler)
                => EndpointSupport.ToCreated(
                    handler.Handle(
                        EndpointSupport.Context(http, productId, organizationId),
                        groupId,
                        new AssignRoleToGroupRequest(roleId, grantId)),
                    AccessManagementEndpoints.Prefix + "/groups/" + groupId + "/roles"))
            .WithName("AssignRoleToGroup")
            .WithSummary("Assigns a role to a group, producing a grant.")
            .WithDescription(
                "Requires **access.assignment.manage**. The group and the role must belong to the same " +
                "product **and** the same organization.\n\n" +
                "`grantId` is an optional query parameter; one is generated when it is omitted. An " +
                "administrator cannot assign a role to a group they belong to.")
            .Produces<GrantResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        group.MapDelete("/{groupId}/roles/{roleId}", (HttpContext http, string groupId, string roleId, string productId, string organizationId, RemoveRoleFromGroupHandler handler)
                => EndpointSupport.ToNoContent(
                    handler.Handle(EndpointSupport.Context(http, productId, organizationId), groupId, roleId)))
            .WithName("RemoveRoleFromGroup")
            .WithSummary("Removes a grant and the scope rows that described it.")
            .WithDescription("Both go in one commit: a scope row describes the reach of a grant that no longer exists.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);
    }
}
