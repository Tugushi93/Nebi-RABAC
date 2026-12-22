using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nebi.AccessManagement.Core.Application.Features.Roles;
using Nebi.AccessManagement.Core.Application.Features.Roles.CreateRole;
using Nebi.AccessManagement.Core.Application.Features.Roles.DeleteRole;
using Nebi.AccessManagement.Core.Application.Features.Roles.GetRole;
using Nebi.AccessManagement.Core.Application.Features.Roles.ListRoles;
using Nebi.AccessManagement.Core.Application.Features.Roles.UpdateRole;

namespace Nebi.AccessManagement.Presentation.Endpoints;

internal static class RoleEndpoints
{
    public static void MapRoleEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup(AccessManagementEndpoints.Prefix + "/roles")
            .WithTags("Access Management / Roles")
            .RequireAuthorization();

        group.MapPost("/list", (HttpContext http, ListRolesBody body, ListRolesHandler handler)
                => EndpointSupport.ToResult(handler.Handle(EndpointSupport.Context(http, body.ProductId, body.OrganizationId))))
            .WithName("ListRoles")
            .WithSummary("Lists the roles of this product.")
            .WithDescription(
                "A role belongs to a product but not to an organization, so the same role is reusable " +
                "across the organizations of its product. The organization in the body is what the " +
                "caller is authorised against.")
            .Produces<IReadOnlyList<RoleResponse>>()
            .Produces(StatusCodes.Status403Forbidden);

        group.MapPost("/get", (HttpContext http, GetRoleBody body, GetRoleHandler handler)
                => EndpointSupport.ToResult(
                    handler.Handle(EndpointSupport.Context(http, body.ProductId, body.OrganizationId), body.RoleId)))
            .WithName("GetRole")
            .WithSummary("Gets one role with its permission keys.")
            .Produces<RoleResponse>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/create", (HttpContext http, CreateRoleBody body, CreateRoleHandler handler)
                => EndpointSupport.ToCreated(
                    handler.Handle(
                        EndpointSupport.Context(http, body.ProductId, body.OrganizationId),
                        new CreateRoleRequest(body.Name, body.RoleId)),
                    AccessManagementEndpoints.Prefix + "/roles/get"))
            .WithName("CreateRole")
            .WithSummary("Creates a role for this product.")
            .WithDescription("Requires access.role.manage in the target organization.")
            .Produces<RoleResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status409Conflict);

        group.MapPost("/update", (HttpContext http, UpdateRoleBody body, UpdateRoleHandler handler)
                => EndpointSupport.ToResult(
                    handler.Handle(
                        EndpointSupport.Context(http, body.ProductId, body.OrganizationId),
                        body.RoleId,
                        new UpdateRoleRequest(body.Name))))
            .WithName("UpdateRole")
            .WithSummary("Renames a role.")
            .Produces<RoleResponse>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/delete", (HttpContext http, DeleteRoleBody body, DeleteRoleHandler handler)
                => EndpointSupport.ToNoContent(
                    handler.Handle(EndpointSupport.Context(http, body.ProductId, body.OrganizationId), body.RoleId)))
            .WithName("DeleteRole")
            .WithSummary("Deletes a role that no group holds.")
            .WithDescription(
                "Refused with 409 while any group still holds the role. Cascading would revoke access " +
                "for every one of them in a single request, with nothing to show how much it took away.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);
    }
}
