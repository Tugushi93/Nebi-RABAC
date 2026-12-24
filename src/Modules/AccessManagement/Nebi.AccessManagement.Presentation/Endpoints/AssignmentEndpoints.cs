using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nebi.AccessManagement.Core.Application.Features.Assignments.CreateAssignment;
using Nebi.AccessManagement.Core.Application.Features.Assignments.RemoveAssignment;

namespace Nebi.AccessManagement.Presentation.Endpoints;

/// <summary>
/// Assigning a role to a group, which produces a assignment.
/// </summary>
/// <remarks>
/// The assignment is the unit that actually gives access, and it is what scope rows attach to. It is a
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

        group.MapPut("/{groupId}/roles/{roleId}", (HttpContext http, string groupId, string roleId, string productId, string organizationId, string? assignmentId, CreateAssignmentHandler handler)
                => EndpointSupport.ToCreated(
                    handler.Handle(
                        EndpointSupport.Context(http, productId, organizationId),
                        groupId,
                        new CreateAssignmentRequest(roleId, assignmentId)),
                    AccessManagementEndpoints.Prefix + "/groups/" + groupId + "/roles"))
            .WithName("CreateAssignment")
            .WithSummary("Assigns a role to a group, producing a assignment.")
            .WithDescription(
                "Requires **access.assignment.manage**. The group and the role must belong to the same " +
                "product **and** the same organization.\n\n" +
                "`assignmentId` is an optional query parameter; one is generated when it is omitted. An " +
                "administrator cannot assign a role to a group they belong to.")
            .Produces<AssignmentResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        group.MapDelete("/{groupId}/roles/{roleId}", (HttpContext http, string groupId, string roleId, string productId, string organizationId, RemoveAssignmentHandler handler)
                => EndpointSupport.ToNoContent(
                    handler.Handle(EndpointSupport.Context(http, productId, organizationId), groupId, roleId)))
            .WithName("RemoveAssignment")
            .WithSummary("Removes a assignment and the scope rows that described it.")
            .WithDescription("Both go in one commit: a scope row describes the reach of a assignment that no longer exists.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);
    }
}
