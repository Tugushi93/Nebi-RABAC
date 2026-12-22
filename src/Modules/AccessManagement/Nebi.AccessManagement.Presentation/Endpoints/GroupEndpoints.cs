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

        group.MapPost("/list", (HttpContext http, ListGroupsBody body, ListGroupsHandler handler)
                => EndpointSupport.ToResult(handler.Handle(EndpointSupport.Context(http, body.ProductId, body.OrganizationId))))
            .WithName("ListGroups")
            .WithSummary("Lists the groups of this product and organization.")
            .Produces<IReadOnlyList<GroupResponse>>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/get", (HttpContext http, GetGroupBody body, GetGroupHandler handler)
                => EndpointSupport.ToResult(
                    handler.Handle(EndpointSupport.Context(http, body.ProductId, body.OrganizationId), body.GroupId)))
            .WithName("GetGroup")
            .WithSummary("Gets one group with its members and assigned roles.")
            .Produces<GroupResponse>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/create", (HttpContext http, CreateGroupBody body, CreateGroupHandler handler)
                => EndpointSupport.ToCreated(
                    handler.Handle(
                        EndpointSupport.Context(http, body.ProductId, body.OrganizationId),
                        new CreateGroupRequest(body.Name, body.GroupId)),
                    AccessManagementEndpoints.Prefix + "/groups/get"))
            .WithName("CreateGroup")
            .WithSummary("Creates a group in this product and organization.")
            .WithDescription("Requires access.group.manage in the target organization.")
            .Produces<GroupResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status409Conflict);

        group.MapPost("/update", (HttpContext http, UpdateGroupBody body, UpdateGroupHandler handler)
                => EndpointSupport.ToResult(
                    handler.Handle(
                        EndpointSupport.Context(http, body.ProductId, body.OrganizationId),
                        body.GroupId,
                        new UpdateGroupRequest(body.Name))))
            .WithName("UpdateGroup")
            .WithSummary("Renames a group.")
            .Produces<GroupResponse>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/delete", (HttpContext http, DeleteGroupBody body, DeleteGroupHandler handler)
                => EndpointSupport.ToNoContent(
                    handler.Handle(EndpointSupport.Context(http, body.ProductId, body.OrganizationId), body.GroupId)))
            .WithName("DeleteGroup")
            .WithSummary("Deletes a group, its memberships and its grants.")
            .WithDescription(
                "Cascades to the memberships, grants and grant scope rows that only existed because of " +
                "the group, in one commit. The audit record keeps the group name.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);
    }
}
