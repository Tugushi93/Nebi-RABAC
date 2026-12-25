using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Tikito.Core.Application;
using Nebi.AccessManagement.Tikito.Core.Application.Features.GroupMembers;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.GroupMembers.RemoveGroupMember;

/// <summary>Takes a user out of a Tikito group.</summary>
public sealed class RemoveGroupMemberHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public RemoveGroupMemberHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult Handle(TikitoRequestContext context, string groupId, string userId)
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

        if (!view.GetGroupMembers(groupId).Any(member => Identifiers.Same(member, userId)))
        {
            return OperationResult.NotFound("Group membership", userId);
        }

        var membership = view.FindMembership(userId, group.OrganizationId);
        if (membership is null)
        {
            return OperationResult.NotFound("Group membership", userId);
        }

        // Revocation is immediate: the next decision reads the published configuration, in which
        // this membership no longer reaches the assignments of this group.
        return _store.Commit(context.ToCommitContext(), draft =>
        {
            draft.GroupMemberships.RemoveAll(link =>
                Identifiers.Same(link.GroupId, groupId) &&
                Identifiers.Same(link.OrganizationMembershipId, membership.MembershipId));

            return MutationOutcome.Changed(new AuditEntry(
                "group.member.removed", nameof(GroupMembership), groupId, PreviousValue: userId));
        });
    }
}
