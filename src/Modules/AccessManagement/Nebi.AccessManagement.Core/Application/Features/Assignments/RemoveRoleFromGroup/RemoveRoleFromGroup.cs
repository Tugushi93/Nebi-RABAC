using Nebi.AccessManagement.Core.Application.Features.Groups.UpdateGroup;
using Nebi.AccessManagement.Core.Application.Features.Roles.UpdateRole;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;

namespace Nebi.AccessManagement.Core.Application.Features.Assignments.RemoveRoleFromGroup;

/// <summary>
/// Removes a grant, and with it the scope rows that only described that grant.
/// </summary>
/// <remarks>
/// Scope belongs to the grant, so removing the grant removes its reach too. Keeping orphaned
/// scope rows would leave configuration that the validator refuses and that would silently apply
/// again if the same role were reassigned later.
/// </remarks>
internal sealed class RemoveRoleFromGroupHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public RemoveRoleFromGroupHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult Handle(AccessContext context, string groupId, string roleId)
    {
        var guard = _guard.Require(context, AdministrativePermissions.AssignmentManage);
        if (!guard.Succeeded)
        {
            return guard;
        }

        var view = guard.Value!;
        var group = view.FindGroup(groupId);

        if (group is null || !UpdateGroupHandler.GroupBelongsToContext(group, context))
        {
            return OperationResult.NotFound("Group", groupId);
        }

        var grant = view.GetGrantsOfGroup(groupId)
            .FirstOrDefault(candidate => UpdateRoleHandler.Same(candidate.RoleId, roleId));

        if (grant is null)
        {
            return OperationResult.NotFound("Grant", groupId + " -> " + roleId);
        }

        var selfGrant = AccessContextGuard.RefuseSelfGrant(view, context.ActorId, groupId);
        if (!selfGrant.Succeeded)
        {
            return selfGrant;
        }

        return _store.Commit(context.ToCommitContext(), draft =>
        {
            draft.ScopeAssignments.RemoveAll(scope => UpdateRoleHandler.Same(scope.GrantId, grant.GrantId));
            draft.GroupRoles.RemoveAll(candidate => UpdateRoleHandler.Same(candidate.GrantId, grant.GrantId));

            return MutationOutcome.Changed(new AuditEntry(
                "grant.removed", nameof(GroupRole), grant.GrantId, PreviousValue: groupId + " -> " + roleId));
        });
    }
}
