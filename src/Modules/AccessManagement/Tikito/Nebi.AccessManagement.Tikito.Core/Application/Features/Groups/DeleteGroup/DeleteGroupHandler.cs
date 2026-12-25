using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Tikito.Core.Application;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Groups;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Groups.DeleteGroup;

/// <summary>
/// Deletes a Tikito group together with everything that only existed because of it.
/// </summary>
/// <remarks>
/// <para>
/// A group is removed along with its memberships, its assignments, and the scope rows of those
/// assignments, all in one commit. Those rows have no meaning without the group, so leaving them
/// would create exactly the dangling relationships the validator refuses.
/// </para>
/// <para>
/// The audit record survives the group and keeps its name and identifier, so the history remains
/// readable after the entity is gone. Access is revoked immediately: the next decision evaluates
/// the published configuration, which no longer contains the assignments.
/// </para>
/// </remarks>
public sealed class DeleteGroupHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public DeleteGroupHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult Handle(TikitoRequestContext context, string groupId)
    {
        ArgumentNullException.ThrowIfNull(context);

        var guard = _guard.Require(context, AdministrativePermissions.GroupManage);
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

        var selfGrant = AccessContextGuard.RefuseSelfGrant(view, context.ActorId, groupId);
        if (!selfGrant.Succeeded)
        {
            return selfGrant;
        }

        return _store.Commit(context.ToCommitContext(), draft =>
        {
            var assignmentIds = draft.Assignments
                .Where(assignment => Identifiers.Same(assignment.GroupId, groupId))
                .Select(assignment => assignment.AssignmentId)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            draft.AssignmentScopes.RemoveAll(scope => assignmentIds.Contains(scope.AssignmentId));
            draft.Assignments.RemoveAll(assignment => Identifiers.Same(assignment.GroupId, groupId));
            draft.GroupMemberships.RemoveAll(link => Identifiers.Same(link.GroupId, groupId));
            draft.Groups.RemoveAll(candidate => Identifiers.Same(candidate.GroupId, groupId));

            return MutationOutcome.Changed(new AuditEntry(
                "group.deleted",
                nameof(Group),
                groupId,
                PreviousValue: group.Name));
        });
    }
}
