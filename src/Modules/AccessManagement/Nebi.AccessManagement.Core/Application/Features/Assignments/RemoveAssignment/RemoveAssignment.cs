using Nebi.AccessManagement.Core.Application.Features.Groups.UpdateGroup;
using Nebi.AccessManagement.Core.Application.Features.Roles.UpdateRole;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;

namespace Nebi.AccessManagement.Core.Application.Features.Assignments.RemoveAssignment;

/// <summary>
/// Removes a assignment, and with it the scope rows that only described that assignment.
/// </summary>
/// <remarks>
/// Scope belongs to the assignment, so removing the assignment removes its reach too. Keeping orphaned
/// scope rows would leave configuration that the validator refuses and that would silently apply
/// again if the same role were reassigned later.
/// </remarks>
internal sealed class RemoveAssignmentHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public RemoveAssignmentHandler(AccessContextGuard guard, IAccessConfigurationStore store)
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

        var assignment = view.GetAssignmentsOfGroup(groupId)
            .FirstOrDefault(candidate => UpdateRoleHandler.Same(candidate.RoleId, roleId));

        if (assignment is null)
        {
            return OperationResult.NotFound("Assignment", groupId + " -> " + roleId);
        }

        var selfGrant = AccessContextGuard.RefuseSelfGrant(view, context.ActorId, groupId);
        if (!selfGrant.Succeeded)
        {
            return selfGrant;
        }

        return _store.Commit(context.ToCommitContext(), draft =>
        {
            draft.AssignmentScopes.RemoveAll(scope => UpdateRoleHandler.Same(scope.AssignmentId, assignment.AssignmentId));
            draft.Assignments.RemoveAll(candidate => UpdateRoleHandler.Same(candidate.AssignmentId, assignment.AssignmentId));

            return MutationOutcome.Changed(new AuditEntry(
                "assignment.removed", nameof(Assignment), assignment.AssignmentId, PreviousValue: groupId + " -> " + roleId));
        });
    }
}
