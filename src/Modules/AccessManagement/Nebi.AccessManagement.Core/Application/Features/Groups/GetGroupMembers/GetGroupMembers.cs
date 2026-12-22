using Nebi.AccessManagement.Core.Domain.Ports;

namespace Nebi.AccessManagement.Core.Application.Features.Groups.GetGroupMembers;

/// <summary>
/// Who is in this group.
/// </summary>
/// <remarks>
/// <para>
/// A read, so it needs <c>access.directory.read</c> rather than <c>access.group.manage</c>:
/// seeing who holds access and deciding who holds it are different rights, and an auditor should
/// be able to do the first without being able to do the second.
/// </para>
/// <para>
/// Each member is reported with the user's own status and with the status of their membership of
/// the organization the group belongs to. Both can be Disabled independently of the membership
/// row existing, and either one means the member is in the group but reaches nothing through it.
/// A list that showed only identifiers would make those two cases look like access that works.
/// </para>
/// </remarks>
internal sealed class GetGroupMembersHandler
{
    private readonly AccessContextGuard _guard;

    public GetGroupMembersHandler(AccessContextGuard guard) => _guard = guard;

    public OperationResult<IReadOnlyList<GroupMemberResponse>> Handle(AccessContext context, string groupId)
    {
        var guard = _guard.Require(context, AdministrativePermissions.DirectoryRead);
        if (!guard.Succeeded)
        {
            return OperationResult<IReadOnlyList<GroupMemberResponse>>.From(guard);
        }

        var view = guard.Value!;
        var group = view.FindGroup(groupId);

        // Ownership, not just existence: a group of another product or organization is not this
        // context's to read, and answering it would leak the membership of a neighbouring tenant.
        if (group is null || !UpdateGroup.UpdateGroupHandler.GroupBelongsToContext(group, context))
        {
            return OperationResult<IReadOnlyList<GroupMemberResponse>>.NotFound("Group", groupId);
        }

        var members = view.GetGroupMembers(groupId)
            .Select(view.FindUser)
            .Where(user => user is not null)
            .Select(user => new GroupMemberResponse(
                user!.UserId,
                user.DisplayName,
                user.Status.ToString(),
                view.IsActiveMember(user.UserId, group.OrganizationId)))
            .OrderBy(member => member.UserId, StringComparer.Ordinal)
            .ToArray();

        return OperationResult<IReadOnlyList<GroupMemberResponse>>.Success(members);
    }
}

/// <param name="Status">The user account's own status: Active or Disabled.</param>
/// <param name="ActiveOrganizationMember">
/// Whether the user still has an active membership of the organization this group belongs to.
/// False means the member is listed but reaches nothing through this group.
/// </param>
public sealed record GroupMemberResponse(
    string UserId,
    string DisplayName,
    string Status,
    bool ActiveOrganizationMember);
