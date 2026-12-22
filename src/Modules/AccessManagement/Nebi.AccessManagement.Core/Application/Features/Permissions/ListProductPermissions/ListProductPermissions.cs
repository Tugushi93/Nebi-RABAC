using Nebi.AccessManagement.Core.Domain.Ports;
namespace Nebi.AccessManagement.Core.Application.Features.Permissions.ListProductPermissions;

/// <summary>
/// The permission catalog of one product.
/// </summary>
/// <remarks>
/// Read only. There is no endpoint that creates a permission: keys are declared in product code
/// with the RequiresPermission attribute and published to the catalog at deploy time. An API that
/// could mint a key would let an administrator invent a permission no product checks, or shadow
/// one that a product does. This phase seeds the catalog instead; the publication endpoint is the
/// next step.
/// </remarks>
internal sealed class ListProductPermissionsHandler
{
    private readonly AccessContextGuard _guard;

    public ListProductPermissionsHandler(AccessContextGuard guard) => _guard = guard;

    public OperationResult<IReadOnlyList<PermissionResponse>> Handle(AccessContext context)
    {
        var guard = _guard.Require(context, AdministrativePermissions.DirectoryRead);
        if (!guard.Succeeded)
        {
            return OperationResult<IReadOnlyList<PermissionResponse>>.From(guard);
        }

        var permissions = guard.Value!
            .GetPermissions(context.ProductId)
            .OrderBy(permission => permission.PermissionKey, StringComparer.Ordinal)
            .Select(permission => new PermissionResponse(
                permission.PermissionKey,
                permission.ProductId,
                permission.TargetDimension.ToString(),
                permission.Status.ToString()))
            .ToArray();

        return OperationResult<IReadOnlyList<PermissionResponse>>.Success(permissions);
    }
}
