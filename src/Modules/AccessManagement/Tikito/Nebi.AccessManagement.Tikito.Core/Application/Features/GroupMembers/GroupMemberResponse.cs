namespace Nebi.AccessManagement.Tikito.Core.Application.Features.GroupMembers;

/// <param name="Status">The user account own status: Active or Disabled.</param>
/// <param name="ActiveOrganizationMember">
/// Whether the user still has an active membership of the organization this group belongs to.
/// False means the member is listed but reaches nothing through this group.
/// </param>
public sealed record GroupMemberResponse(
    string UserId,
    string DisplayName,
    string Status,
    bool ActiveOrganizationMember);
