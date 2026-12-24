namespace Nebi.AccessManagement.Platform.Core.Application.Features.RoleTemplates.SetRoleTemplatePermissions;

/// <param name="PermissionKeys">The complete set after this call, not an addition.</param>
public sealed record SetRoleTemplatePermissionsCommand(IReadOnlyList<string> PermissionKeys);
