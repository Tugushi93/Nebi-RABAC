using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Tikito.Core.Application;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Permissions;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Permissions.AddRolePermission;

/// <summary>Attaches a Tikito permission key to a Tikito role.</summary>
public sealed class AddRolePermissionHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public AddRolePermissionHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult Handle(TikitoRequestContext context, string roleId, string permissionKey)
    {
        ArgumentNullException.ThrowIfNull(context);

        var guard = _guard.Require(context, AdministrativePermissions.PermissionManage);
        if (!guard.Succeeded)
        {
            return guard;
        }

        var view = guard.Value!;
        var role = view.FindRole(roleId);

        if (role is null || !RoleOwnership.BelongsTo(role, context))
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
        if (!Identifiers.Same(permission.ProductId, role.ProductId))
        {
            return OperationResult.Invalid(
                $"Permission {permissionKey} belongs to product {permission.ProductId}, " +
                $"but role {roleId} belongs to product {role.ProductId}.");
        }

        if (view.GetRolePermissions(roleId).Any(key => Identifiers.Same(key, permissionKey)))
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
