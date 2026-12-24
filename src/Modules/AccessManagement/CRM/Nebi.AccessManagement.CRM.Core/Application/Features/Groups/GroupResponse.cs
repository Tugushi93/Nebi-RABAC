namespace Nebi.AccessManagement.CRM.Core.Application.Features.Groups;

/// <summary>A CRM group as the Access Management API presents it.</summary>
/// <remarks>
/// <paramref name="ProductId"/> is always <c>crm</c>. It is reported rather than accepted: the
/// route decides the product, so this is the server stating what it did, not an input the caller
/// could have set.
/// </remarks>
public sealed record GroupResponse(
    string GroupId,
    string Name,
    string ProductId,
    string OrganizationId,
    IReadOnlyList<string> MemberUserIds,
    IReadOnlyList<string> RoleIds);
