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
        var catalog = endpoints
            .MapGroup(AccessManagementEndpoints.Prefix + "/permissions")
            .WithTags("Access Management / Permissions")
            .RequireAuthorization();

        catalog.MapGet("/", (HttpContext http, string productId, string organizationId, ListProductPermissionsHandler handler)
                => EndpointSupport.ToResult(handler.Handle(EndpointSupport.Context(http, productId, organizationId))))
            .WithName("ListProductPermissions")
            .WithSummary("Lists the permission catalog of this product.")
            .WithDescription(
                "Read only. Keys are declared in product code with the RequiresPermission attribute and " +
                "published to the catalog at deploy time; this phase seeds them. There is no endpoint " +
                "that mints a key, because an invented key is one no product checks.\n\n" +
                "The catalog is shared by every organization using the product. What is " +
                "organization-specific is which role carries which key.")
            .Produces<IReadOnlyList<PermissionResponse>>()
            .Produces(StatusCodes.Status403Forbidden);

        // A role's permission set is a relationship between a role and a catalog key, addressed by
        // both ends. PUT is idempotent by construction, which is what a assignment of a permission
        // should be.
        var roles = endpoints
            .MapGroup(AccessManagementEndpoints.Prefix + "/roles")
            .WithTags("Access Management / Permissions")
            .RequireAuthorization();

        roles.MapPut("/{roleId}/permissions/{permissionKey}", (HttpContext http, string roleId, string permissionKey, string productId, string organizationId, AttachPermissionToRoleHandler handler)
                => EndpointSupport.ToNoContent(
                    handler.Handle(EndpointSupport.Context(http, productId, organizationId), roleId, permissionKey)))
            .WithName("AttachPermissionToRole")
            .WithSummary("Attaches a catalog permission to a role.")
            .WithDescription(
                "Requires **access.permission.manage**. The permission and the role must belong to the " +
                "same product, and the role must belong to the organization in the query — a role of " +
                "another organization answers 404 and cannot be modified from here.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        roles.MapDelete("/{roleId}/permissions/{permissionKey}", (HttpContext http, string roleId, string permissionKey, string productId, string organizationId, RemovePermissionFromRoleHandler handler)
                => EndpointSupport.ToNoContent(
                    handler.Handle(EndpointSupport.Context(http, productId, organizationId), roleId, permissionKey)))
            .WithName("RemovePermissionFromRole")
            .WithSummary("Removes a permission from a role.")
            .WithDescription("Takes effect for the next authorization decision. Nothing caches the old value.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);
    }
}
