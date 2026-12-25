using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Tikito.Core.Application;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Permissions;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Permissions.GetPermissions;

/// <summary>
/// The Tikito permission catalogue.
/// </summary>
/// <remarks>
/// Read only. There is no endpoint that creates a permission: keys are declared in Tikito code and
/// published to the catalogue at deploy time. An API that could mint a key would let an
/// administrator invent a permission no product checks, or shadow one that a product does.
/// </remarks>
public sealed class GetPermissionsHandler
{
    private readonly AccessContextGuard _guard;

    public GetPermissionsHandler(AccessContextGuard guard) => _guard = guard;

    public OperationResult<IReadOnlyList<PermissionResponse>> Handle(TikitoRequestContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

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
