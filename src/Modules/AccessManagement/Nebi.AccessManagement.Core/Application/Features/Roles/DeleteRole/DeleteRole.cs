using Nebi.AccessManagement.Core.Application.Features.Roles.UpdateRole;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;

namespace Nebi.AccessManagement.Core.Application.Features.Roles.DeleteRole;

/// <summary>
/// Deletes a role that nothing is using.
/// </summary>
/// <remarks>
/// Delete behaviour: a role still assigned to any group is refused rather than cascaded. Deleting
/// it would silently revoke access for every group holding it, with one request and no sign of
/// how much it took away. Unassigning first makes that visible, one group at a time, and each
/// step is audited. The role permission links are removed with the role, since they have no
/// meaning without it.
/// </remarks>
internal sealed class DeleteRoleHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public DeleteRoleHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult Handle(AccessContext context, string roleId)
    {
        var guard = _guard.Require(context, AdministrativePermissions.RoleManage);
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

        var assignedTo = view.GetGrantsOfRole(roleId).Select(grant => grant.GroupId).ToArray();
        if (assignedTo.Length > 0)
        {
            return OperationResult.Conflict(
                $"Role {roleId} is still assigned to {assignedTo.Length} group(s): " +
                string.Join(", ", assignedTo) + ". Remove the assignments first.");
        }

        return _store.Commit(context.ToCommitContext(), draft =>
        {
            draft.RolePermissions.RemoveAll(link => UpdateRoleHandler.Same(link.RoleId, roleId));
            draft.Roles.RemoveAll(candidate => UpdateRoleHandler.Same(candidate.RoleId, roleId));

            return MutationOutcome.Changed(new AuditEntry(
                "role.deleted", nameof(Role), roleId, PreviousValue: role.Name));
        });
    }
}
