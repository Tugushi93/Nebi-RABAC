using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nebi.AccessManagement.Core.Application.Features.Groups.AddGroupMember;
using Nebi.AccessManagement.Core.Application.Features.Groups.GetGroupMembers;
using Nebi.AccessManagement.Core.Application.Features.Groups.RemoveGroupMember;

namespace Nebi.AccessManagement.Presentation.Endpoints;

/// <summary>
/// Who is in a group, and how they get in and out.
/// </summary>
/// <remarks>
/// Group membership is the only way a user comes to hold anything, so it is the surface where
/// access is actually given and taken away. It has its own group here rather than sitting under
/// Users or Groups because that is what someone looks for when they need to grant or revoke.
/// </remarks>
internal static class GroupMembershipEndpoints
{
    public static void MapGroupMembershipEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup(AccessManagementEndpoints.Prefix + "/groups")
            .WithTags("Access Management / Group Memberships")
            .RequireAuthorization();

        group.MapPost("/list-members", (HttpContext http, ListGroupMembersBody body, GetGroupMembersHandler handler)
                => EndpointSupport.ToResult(
                    handler.Handle(EndpointSupport.Context(http, body.ProductId, body.OrganizationId), body.GroupId)))
            .WithName("ListGroupMembers")
            .WithSummary("Lists the members of a group.")
            .WithDescription(
                "Requires **access.directory.read**. Seeing who holds access and deciding who holds it " +
                "are different rights.\n\n" +
                "`status` is the user account's own; `activeOrganizationMember` says whether they still " +
                "belong to the organization the group is in. Either one being false means the member is " +
                "listed but reaches nothing through this group.")
            .Produces<IReadOnlyList<GroupMemberResponse>>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/add-member", (HttpContext http, AddGroupMemberBody body, AddGroupMemberHandler handler)
                => EndpointSupport.ToNoContent(
                    handler.Handle(EndpointSupport.Context(http, body.ProductId, body.OrganizationId), body.GroupId, body.UserId)))
            .WithName("AddGroupMember")
            .WithSummary("Adds a user to a group.")
            .WithDescription(
                "Requires **access.group.manage**. The group must belong to this product and " +
                "organization, the user must exist, be active, and be an active member of the " +
                "organization the group belongs to.\n\n" +
                "An administrator cannot add themselves: granting yourself what a group holds turns the " +
                "right to administer access into the right to hold it.\n\n" +
                "The change takes effect on the next decision. The configuration is republished and the " +
                "engine reads the current one per request, so no token is reissued and the caller does " +
                "not sign in again.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        group.MapPost("/remove-member", (HttpContext http, RemoveGroupMemberBody body, RemoveGroupMemberHandler handler)
                => EndpointSupport.ToNoContent(
                    handler.Handle(EndpointSupport.Context(http, body.ProductId, body.OrganizationId), body.GroupId, body.UserId)))
            .WithName("RemoveGroupMember")
            .WithSummary("Removes a user from a group.")
            .WithDescription(
                "Requires **access.group.manage**. Revocation is immediate for the same reason the grant " +
                "is: the next decision reads the published configuration, in which this user no longer " +
                "reaches the grants of this group. An unexpired token does not keep the access alive.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);
    }
}
