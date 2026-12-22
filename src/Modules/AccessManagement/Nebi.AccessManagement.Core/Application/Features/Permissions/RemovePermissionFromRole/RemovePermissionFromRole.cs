using Nebi.AccessManagement.Core.Application.Features.Roles.UpdateRole;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;

namespace Nebi.AccessManagement.Core.Application.Features.Permissions.RemovePermissionFromRole;

internal sealed class RemovePermissionFromRoleHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public RemovePermissionFromRoleHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult Handle(AccessContext context, string roleId, string permissionKey)
    {
        var guard = _guard.Require(context, AdministrativePermissions.PermissionManage);
        if (!guard.Succeeded)
        {
            return guard;
        }

        var view = guard.Value!;
        var role = view.FindRole(roleId);

        if (role is null || !UpdateRoleHandler.Same(role.ProductId, context.ProductId))
        {
            return OperationResult.NotFound("Role", roleId);
        }

        if (!view.GetRolePermissions(roleId).Any(key => UpdateRoleHandler.Same(key, permissionKey)))
        {
            return OperationResult.NotFound("Role permission", permissionKey);
        }

        // Revocation takes effect for the next decision: the published configuration no longer
        // carries the key, and nothing caches the old one.
        return _store.Commit(context.ToCommitContext(), draft =>
        {
            draft.RolePermissions.RemoveAll(link =>
                UpdateRoleHandler.Same(link.RoleId, roleId) && UpdateRoleHandler.Same(link.PermissionKey, permissionKey));

            return MutationOutcome.Changed(new AuditEntry(
                "role.permission.removed", nameof(RolePermission), roleId, PreviousValue: permissionKey));
        });
    }
}
