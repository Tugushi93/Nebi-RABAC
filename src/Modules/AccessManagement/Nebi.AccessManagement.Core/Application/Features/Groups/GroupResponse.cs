namespace Nebi.AccessManagement.Core.Application.Features.Groups;

/// <summary>A group as the Access Management API presents it.</summary>
public sealed record GroupResponse(
    string GroupId,
    string Name,
    string ProductId,
    string OrganizationId,
    IReadOnlyList<string> MemberUserIds,
    IReadOnlyList<string> RoleIds);
