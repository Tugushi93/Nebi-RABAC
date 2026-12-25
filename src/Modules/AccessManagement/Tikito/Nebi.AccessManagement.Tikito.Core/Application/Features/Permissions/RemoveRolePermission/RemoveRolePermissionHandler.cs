using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Tikito.Core.Application;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Permissions;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Permissions.RemoveRolePermission;

/// <summary>Takes a permission key off a Tikito role.</summary>
public sealed class RemoveRolePermissionHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public RemoveRolePermissionHandler(AccessContextGuard guard, IAccessConfigurationStore store)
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

        if (!view.GetRolePermissions(roleId).Any(key => Identifiers.Same(key, permissionKey)))
        {
            return OperationResult.NotFound("Role permission", permissionKey);
        }

        // Revocation takes effect for the next decision: the published configuration no longer
        // carries the key, and nothing caches the old one.
        return _store.Commit(context.ToCommitContext(), draft =>
        {
            draft.RolePermissions.RemoveAll(link =>
                Identifiers.Same(link.RoleId, roleId) && Identifiers.Same(link.PermissionKey, permissionKey));

            return MutationOutcome.Changed(new AuditEntry(
                "role.permission.removed", nameof(RolePermission), roleId, PreviousValue: permissionKey));
        });
    }
}
