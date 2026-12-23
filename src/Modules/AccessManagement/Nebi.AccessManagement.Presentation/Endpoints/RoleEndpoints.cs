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

        group.MapGet("/", (HttpContext http, string productId, string organizationId, ListRolesHandler handler)
                => EndpointSupport.ToResult(handler.Handle(EndpointSupport.Context(http, productId, organizationId))))
            .WithName("ListRoles")
            .WithSummary("Lists the roles this organization owns in this product.")
            .WithDescription(
                "A role belongs to exactly one organization and one product. A role of another " +
                "organization is not returned here and is not addressable through any route below.\n\n" +
                "`roleType` distinguishes a **Default** role, provisioned from the product template when " +
                "the product was enabled for this organization, from a **Custom** role an administrator " +
                "created.")
            .Produces<IReadOnlyList<RoleResponse>>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        group.MapGet("/{roleId}", (HttpContext http, string roleId, string productId, string organizationId, GetRoleHandler handler)
                => EndpointSupport.ToResult(
                    handler.Handle(EndpointSupport.Context(http, productId, organizationId), roleId)))
            .WithName("GetRole")
            .WithSummary("Gets one role with its permission keys.")
            .Produces<RoleResponse>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/", (HttpContext http, string productId, string organizationId, CreateRoleBody body, CreateRoleHandler handler)
                => EndpointSupport.ToCreated(
                    handler.Handle(
                        EndpointSupport.Context(http, productId, organizationId),
                        new CreateRoleRequest(body.Name, body.RoleId, body.PermissionKeys)),
                    AccessManagementEndpoints.Prefix + "/roles"))
            .WithName("CreateRole")
            .WithSummary("Creates a Custom role for this product and organization.")
            .WithDescription(
                "Requires **access.role.manage**. `permissionKeys` is optional and is validated against " +
                "this product's own catalog; a role with none is valid.")
            .Produces<RoleResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status409Conflict);

        group.MapPut("/{roleId}", (HttpContext http, string roleId, string productId, string organizationId, RenameRoleBody body, UpdateRoleHandler handler)
                => EndpointSupport.ToResult(
                    handler.Handle(
                        EndpointSupport.Context(http, productId, organizationId),
                        roleId,
                        new UpdateRoleRequest(body.Name))))
            .WithName("UpdateRole")
            .WithSummary("Renames a role.")
            .Produces<RoleResponse>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/{roleId}", (HttpContext http, string roleId, string productId, string organizationId, DeleteRoleHandler handler)
                => EndpointSupport.ToNoContent(
                    handler.Handle(EndpointSupport.Context(http, productId, organizationId), roleId)))
            .WithName("DeleteRole")
            .WithSummary("Deletes a Custom role that no group holds.")
            .WithDescription(
                "Refused with 409 while any group of this organization still holds it. A **Default** " +
                "role cannot be deleted at all: its permissions are the organization's to customise, but " +
                "re-enabling the product would put the role back and any group still expecting it would " +
                "have been broken in the meantime.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);
    }
}
