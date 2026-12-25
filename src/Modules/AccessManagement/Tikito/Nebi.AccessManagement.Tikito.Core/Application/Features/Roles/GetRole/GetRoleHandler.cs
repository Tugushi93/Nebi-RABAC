using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Tikito.Core.Application;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Roles;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Roles.GetRole;

/// <summary>One Tikito role with the permission keys it carries.</summary>
public sealed class GetRoleHandler
{
    private readonly AccessContextGuard _guard;

    public GetRoleHandler(AccessContextGuard guard) => _guard = guard;

    public OperationResult<RoleResponse> Handle(TikitoRequestContext context, string roleId)
    {
        ArgumentNullException.ThrowIfNull(context);

        var guard = _guard.Require(context, AdministrativePermissions.DirectoryRead);
        if (!guard.Succeeded)
        {
            return OperationResult<RoleResponse>.From(guard);
        }

        var view = guard.Value!;
        var role = view.FindRole(roleId);

        if (role is null || !RoleOwnership.BelongsTo(role, context))
        {
            return OperationResult<RoleResponse>.NotFound("Role", roleId);
        }

        return OperationResult<RoleResponse>.Success(
            RoleResponse.Describe(role, view.GetRolePermissions(role.RoleId)));
    }
}
