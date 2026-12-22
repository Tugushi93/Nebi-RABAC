using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;

namespace Nebi.AccessManagement.Core.Application.Features.Groups.RemoveGroupMember;

internal sealed class RemoveGroupMemberHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public RemoveGroupMemberHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult Handle(AccessContext context, string groupId, string userId)
    {
        var guard = _guard.Require(context, AdministrativePermissions.GroupManage);
        if (!guard.Succeeded)
        {
            return guard;
        }

        var view = guard.Value!;
        var group = view.FindGroup(groupId);

        if (group is null || !UpdateGroup.UpdateGroupHandler.GroupBelongsToContext(group, context))
        {
            return OperationResult.NotFound("Group", groupId);
        }

        if (!view.GetGroupMembers(groupId).Any(member => UpdateGroup.UpdateGroupHandler.Same(member, userId)))
        {
            return OperationResult.NotFound("Group membership", userId);
        }

        // Revocation is immediate: the next decision reads the published configuration, in which
        // this user no longer reaches the grants of this group.
        return _store.Commit(context.ToCommitContext(), draft =>
        {
            draft.UserGroups.RemoveAll(link =>
                UpdateGroup.UpdateGroupHandler.Same(link.GroupId, groupId) && UpdateGroup.UpdateGroupHandler.Same(link.UserId, userId));

            return MutationOutcome.Changed(new AuditEntry(
                "group.member.removed", nameof(UserGroup), groupId, PreviousValue: userId));
        });
    }
}
