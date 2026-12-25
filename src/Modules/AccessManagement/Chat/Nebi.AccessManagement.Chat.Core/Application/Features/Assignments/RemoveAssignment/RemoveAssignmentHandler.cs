using Nebi.AccessManagement.Chat.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Chat.Core.Application;
using Nebi.AccessManagement.Chat.Core.Application.Features.Assignments;

namespace Nebi.AccessManagement.Chat.Core.Application.Features.Assignments.RemoveAssignment;

/// <summary>
/// Removes an assignment.
/// </summary>
public sealed class RemoveAssignmentHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public RemoveAssignmentHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult Handle(ChatRequestContext context, string groupId, string roleId)
    {
        ArgumentNullException.ThrowIfNull(context);

        var guard = _guard.Require(context, AdministrativePermissions.AssignmentManage);
        if (!guard.Succeeded)
        {
            return guard;
        }

        var view = guard.Value!;
        var group = view.FindGroup(groupId);

        if (group is null || !GroupOwnership.BelongsTo(group, context))
        {
            return OperationResult.NotFound("Group", groupId);
        }

        var assignment = view.GetAssignmentsOfGroup(groupId)
            .FirstOrDefault(candidate => Identifiers.Same(candidate.RoleId, roleId));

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
            draft.AssignmentScopes.RemoveAll(scope => Identifiers.Same(scope.AssignmentId, assignment.AssignmentId));
            draft.Assignments.RemoveAll(candidate => Identifiers.Same(candidate.AssignmentId, assignment.AssignmentId));

            return MutationOutcome.Changed(new AuditEntry(
                "assignment.removed", nameof(Assignment), assignment.AssignmentId, PreviousValue: groupId + " -> " + roleId));
        });
    }
}
