using Nebi.AccessManagement.Core.Application.Features.Groups.UpdateGroup;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;

namespace Nebi.AccessManagement.Core.Application.Features.Groups.DeleteGroup;

/// <summary>
/// Deletes a group together with everything that only existed because of it.
/// </summary>
/// <remarks>
/// <para>
/// Delete behaviour: a group is removed along with its memberships, its grants, and the scope
/// rows of those grants, all in one commit. Those rows have no meaning without the group, so
/// leaving them would create exactly the dangling relationships the validator refuses.
/// </para>
/// <para>
/// The audit record survives the group and keeps its name and identifier, so the history remains
/// readable after the entity is gone. Access is revoked immediately: the next decision evaluates
/// the published configuration, which no longer contains the grants.
/// </para>
/// </remarks>
internal sealed class DeleteGroupHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public DeleteGroupHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult Handle(AccessContext context, string groupId)
    {
        var guard = _guard.Require(context, AdministrativePermissions.GroupManage);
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

        var selfGrant = AccessContextGuard.RefuseSelfGrant(view, context.ActorId, groupId);
        if (!selfGrant.Succeeded)
        {
            return selfGrant;
        }

        return _store.Commit(context.ToCommitContext(), draft =>
        {
            var grantIds = draft.GroupRoles
                .Where(grant => UpdateGroupHandler.Same(grant.GroupId, groupId))
                .Select(grant => grant.GrantId)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            draft.ScopeAssignments.RemoveAll(scope => grantIds.Contains(scope.GrantId));
            draft.GroupRoles.RemoveAll(grant => UpdateGroupHandler.Same(grant.GroupId, groupId));
            draft.UserGroups.RemoveAll(link => UpdateGroupHandler.Same(link.GroupId, groupId));
            draft.Groups.RemoveAll(candidate => UpdateGroupHandler.Same(candidate.GroupId, groupId));

            return MutationOutcome.Changed(new AuditEntry(
                "group.deleted",
                nameof(Group),
                groupId,
                PreviousValue: group.Name));
        });
    }
}
