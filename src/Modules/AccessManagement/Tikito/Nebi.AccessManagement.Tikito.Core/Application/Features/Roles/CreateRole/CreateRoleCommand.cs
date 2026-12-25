namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Roles.CreateRole;

/// <param name="RoleId">Optional. Generated when omitted.</param>
/// <param name="PermissionKeys">
/// Optional. Keys from the Tikito catalogue to attach as the role is created. A Custom role with
/// none is valid and is what you get by omitting this.
/// </param>
public sealed record CreateRoleCommand(
    string Name,
    string? RoleId = null,
    IReadOnlyList<string>? PermissionKeys = null);
