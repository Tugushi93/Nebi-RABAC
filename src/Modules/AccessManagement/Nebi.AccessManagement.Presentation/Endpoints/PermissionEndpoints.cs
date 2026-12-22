using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nebi.AccessManagement.Core.Application.Features.Permissions;
using Nebi.AccessManagement.Core.Application.Features.Permissions.AttachPermissionToRole;
using Nebi.AccessManagement.Core.Application.Features.Permissions.ListProductPermissions;
using Nebi.AccessManagement.Core.Application.Features.Permissions.RemovePermissionFromRole;

namespace Nebi.AccessManagement.Presentation.Endpoints;

internal static class PermissionEndpoints
{
    public static void MapPermissionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup(AccessManagementEndpoints.Prefix + "/permissions")
            .WithTags("Access Management / Permissions")
            .RequireAuthorization();

        group.MapPost("/list", (HttpContext http, ListPermissionsBody body, ListProductPermissionsHandler handler)
                => EndpointSupport.ToResult(handler.Handle(EndpointSupport.Context(http, body.ProductId, body.OrganizationId))))
            .WithName("ListProductPermissions")
            .WithSummary("Lists the permission catalog of this product.")
            .WithDescription(
                "Read only. Keys are declared in product code with the RequiresPermission attribute and " +
                "published to the catalog at deploy time; this phase seeds them. There is no endpoint " +
                "that mints a key, because an invented key is one no product checks.")
            .Produces<IReadOnlyList<PermissionResponse>>()
            .Produces(StatusCodes.Status403Forbidden);

        group.MapPost("/attach-to-role", (HttpContext http, AttachPermissionBody body, AttachPermissionToRoleHandler handler)
                => EndpointSupport.ToNoContent(
                    handler.Handle(
                        EndpointSupport.Context(http, body.ProductId, body.OrganizationId),
                        body.RoleId,
                        body.PermissionKey)))
            .WithName("AttachPermissionToRole")
            .WithSummary("Attaches a catalog permission to a role.")
            .WithDescription(
                "The permission and the role must belong to the same product. Requires " +
                "access.permission.manage in the target organization.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        group.MapPost("/remove-from-role", (HttpContext http, RemovePermissionBody body, RemovePermissionFromRoleHandler handler)
                => EndpointSupport.ToNoContent(
                    handler.Handle(
                        EndpointSupport.Context(http, body.ProductId, body.OrganizationId),
                        body.RoleId,
                        body.PermissionKey)))
            .WithName("RemovePermissionFromRole")
            .WithSummary("Removes a permission from a role.")
            .WithDescription("Takes effect for the next authorization decision. Nothing caches the old value.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);
    }
}
