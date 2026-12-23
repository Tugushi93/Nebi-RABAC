using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.Application.Features.Roles.UpdateRole;

namespace Nebi.AccessManagement.Core.Application.Features.Roles.GetRole;

internal sealed class GetRoleHandler
{
    private readonly AccessContextGuard _guard;

    public GetRoleHandler(AccessContextGuard guard) => _guard = guard;

    public OperationResult<RoleResponse> Handle(AccessContext context, string roleId)
    {
        var guard = _guard.Require(context, AdministrativePermissions.DirectoryRead);
        if (!guard.Succeeded)
        {
            return OperationResult<RoleResponse>.From(guard);
        }

        var view = guard.Value!;
        var role = view.FindRole(roleId);

        if (role is null || !UpdateRoleHandler.RoleBelongsToContext(role, context))
        {
            return OperationResult<RoleResponse>.NotFound("Role", roleId);
        }

        return OperationResult<RoleResponse>.Success(
            UpdateRoleHandler.Describe(role, view.GetRolePermissions(role.RoleId)));
    }
}
