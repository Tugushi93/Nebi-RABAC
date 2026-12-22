using Nebi.AccessManagement.Core.Application.Features.Roles.UpdateRole;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;

namespace Nebi.AccessManagement.Core.Application.Features.Permissions.AttachPermissionToRole;

internal sealed class AttachPermissionToRoleHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public AttachPermissionToRoleHandler(AccessContextGuard guard, IAccessConfigurationStore store)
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

        var permission = view.FindPermission(permissionKey);
        if (permission is null)
        {
            return OperationResult.NotFound("Permission", permissionKey);
        }

        // Product isolation, checked here so the caller gets a useful message rather than the
        // validator refusing the whole commit.
        if (!UpdateRoleHandler.Same(permission.ProductId, role.ProductId))
        {
            return OperationResult.Invalid(
                $"Permission {permissionKey} belongs to product {permission.ProductId}, " +
                $"but role {roleId} belongs to product {role.ProductId}.");
        }

        if (view.GetRolePermissions(roleId).Any(key => UpdateRoleHandler.Same(key, permissionKey)))
        {
            return OperationResult.Conflict($"Role {roleId} already carries {permissionKey}.");
        }

        return _store.Commit(context.ToCommitContext(), draft =>
        {
            draft.RolePermissions.Add(new RolePermission(role.RoleId, permission.PermissionKey));

            return MutationOutcome.Changed(new AuditEntry(
                "role.permission.attached", nameof(RolePermission), roleId, NewValue: permission.PermissionKey));
        });
    }
}
