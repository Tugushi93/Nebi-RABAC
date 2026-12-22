namespace Nebi.AccessManagement.Core.Application.Features.Users;

public sealed record ProductUserResponse(
    string UserId,
    string DisplayName,
    string Status,
    IReadOnlyList<string> GroupIds);

/// <param name="PermissionKeys">
/// What the user holds here. A scope-bearing key listed here means the key is held, not that any
/// particular target is reachable: only a decision answers that, and only per target.
/// </param>
public sealed record UserAccessResponse(
    string UserId,
    string ProductId,
    string OrganizationId,
    string Reason,
    IReadOnlyList<string> PermissionKeys,
    IReadOnlyList<UserGrantResponse> Grants);

public sealed record UserGrantResponse(
    string GrantId,
    string GroupId,
    string GroupName,
    string RoleId,
    string RoleName,
    IReadOnlyList<string> PermissionKeys,
    IReadOnlyList<string> Scopes);
