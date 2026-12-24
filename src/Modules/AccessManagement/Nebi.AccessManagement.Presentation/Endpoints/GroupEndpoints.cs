using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nebi.AccessManagement.Core.Application.Features.Groups;
using Nebi.AccessManagement.Core.Application.Features.Groups.CreateGroup;
using Nebi.AccessManagement.Core.Application.Features.Groups.DeleteGroup;
using Nebi.AccessManagement.Core.Application.Features.Groups.GetGroup;
using Nebi.AccessManagement.Core.Application.Features.Groups.ListGroups;
using Nebi.AccessManagement.Core.Application.Features.Groups.UpdateGroup;

namespace Nebi.AccessManagement.Presentation.Endpoints;

internal static class GroupEndpoints
{
    public static void MapGroupEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup(AccessManagementEndpoints.Prefix + "/groups")
            .WithTags("Access Management / Groups")
            .RequireAuthorization();

        group.MapGet("/", (HttpContext http, string productId, string organizationId, ListGroupsHandler handler)
                => EndpointSupport.ToResult(handler.Handle(EndpointSupport.Context(http, productId, organizationId))))
            .WithName("ListGroups")
            .WithSummary("Lists the groups of this product and organization.")
            .WithDescription("Requires **access.directory.read** in the organization named by the query.")
            .Produces<IReadOnlyList<GroupResponse>>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        group.MapGet("/{groupId}", (HttpContext http, string groupId, string productId, string organizationId, GetGroupHandler handler)
                => EndpointSupport.ToResult(
                    handler.Handle(EndpointSupport.Context(http, productId, organizationId), groupId)))
            .WithName("GetGroup")
            .WithSummary("Gets one group with its members and assigned roles.")
            .Produces<GroupResponse>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/", (HttpContext http, string productId, string organizationId, CreateGroupBody body, CreateGroupHandler handler)
                => EndpointSupport.ToCreated(
                    handler.Handle(
                        EndpointSupport.Context(http, productId, organizationId),
                        new CreateGroupRequest(body.Name, body.GroupId)),
                    AccessManagementEndpoints.Prefix + "/groups"))
            .WithName("CreateGroup")
            .WithSummary("Creates a group in this product and organization.")
            .WithDescription("Requires **access.group.manage** in the target organization.")
            .Produces<GroupResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status409Conflict);

        group.MapPut("/{groupId}", (HttpContext http, string groupId, string productId, string organizationId, RenameGroupBody body, UpdateGroupHandler handler)
                => EndpointSupport.ToResult(
                    handler.Handle(
                        EndpointSupport.Context(http, productId, organizationId),
                        groupId,
                        new UpdateGroupRequest(body.Name))))
            .WithName("UpdateGroup")
            .WithSummary("Renames a group.")
            .WithDescription("Renaming changes no access.")
            .Produces<GroupResponse>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/{groupId}", (HttpContext http, string groupId, string productId, string organizationId, DeleteGroupHandler handler)
                => EndpointSupport.ToNoContent(
                    handler.Handle(EndpointSupport.Context(http, productId, organizationId), groupId)))
            .WithName("DeleteGroup")
            .WithSummary("Deletes a group, its memberships and its assignments.")
            .WithDescription(
                "Cascades to the memberships, assignments and assignment scope rows that only existed because of " +
                "the group, in one commit. The audit record keeps the group name.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);
    }
}
