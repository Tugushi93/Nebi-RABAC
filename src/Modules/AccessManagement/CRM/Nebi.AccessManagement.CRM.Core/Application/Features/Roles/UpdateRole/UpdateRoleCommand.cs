namespace Nebi.AccessManagement.CRM.Core.Application.Features.Roles.UpdateRole;

/// <summary>Renames a role. The permission set is changed through the Permissions slices.</summary>
public sealed record UpdateRoleCommand(string Name);
