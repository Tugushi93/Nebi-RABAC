using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Tikito.Core.Application;
using Nebi.AccessManagement.Tikito.Core.Application.Features.GroupMembers;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.GroupMembers.AddGroupMember;

/// <summary>
/// Puts a user into a Tikito group, which is how a user comes to hold whatever that group is granted.
/// </summary>
/// <remarks>
/// <para>
/// Membership is the only way access is given here: a user holds a permission because a group
/// they are in carries a role that carries it. Nothing is granted to a user directly, so this is
/// the one write that changes what somebody can do.
/// </para>
/// <para>
/// It takes effect on the next decision. The commit publishes a new configuration view and the
/// authorization engine reads the current one per request, so nothing is cached against a token
/// and no sign-out, refresh or new JWT is involved. A token says who the caller is; the
/// configuration says what they may do.
/// </para>
/// </remarks>
public sealed class AddGroupMemberHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public AddGroupMemberHandler(AccessContextGuard guard, IAccessConfigurationStore store)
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

        var user = view.FindUser(userId);
        if (user is null)
        {
            return OperationResult.NotFound("User", userId);
        }

        // A disabled user is refused every decision anyway, so adding one grants nothing today.
        // It does leave a membership that silently becomes live the moment the account is
        // re-enabled, which is access nobody reviewed. Refusing here keeps the decision to give
        // someone access and the decision to re-enable them as two separate, visible acts.
        if (user.Status != EntityStatus.Active)
        {
            return OperationResult.Invalid(
                $"User {userId} is {user.Status} and cannot be added to a group.");
        }

        if (Identifiers.Same(userId, context.ActorId))
        {
            // Adding yourself to a group is granting yourself whatever the group holds.
            return OperationResult.Forbidden(
                "An administrator cannot add themselves to a group. Ask another administrator.");
        }

        // Organization isolation, checked here so the caller gets a clear message. The validator
        // enforces the same rule as an invariant on the whole configuration.
        if (!view.IsActiveMember(userId, group.OrganizationId))
        {
            return OperationResult.Invalid(
                $"User {userId} has no active membership of organization {group.OrganizationId}, " +
                "which the group belongs to.");
        }

        if (view.GetGroupMembers(groupId).Any(member => Identifiers.Same(member, userId)))
        {
            return OperationResult.Conflict($"User {userId} is already a member of group {groupId}.");
        }

        // The group membership is stored against the organization membership, not the user. The
        // API speaks in user identifiers and this is where that is resolved: the caller never
        // has to know the membership identifier exists, and the stored relationship cannot name
        // a user who does not belong to the group organization.
        var membership = view.FindMembership(user.UserId, group.OrganizationId);
        if (membership is null)
        {
            return OperationResult.Invalid(
                $"User {userId} has no membership of organization {group.OrganizationId}, " +
                "which the group belongs to.");
        }

        return _store.Commit(context.ToCommitContext(), draft =>
        {
            draft.GroupMemberships.Add(new GroupMembership(membership.MembershipId, group.GroupId));

            return MutationOutcome.Changed(new AuditEntry(
                "group.member.added", nameof(GroupMembership), groupId, NewValue: user.UserId));
        });
    }
}
