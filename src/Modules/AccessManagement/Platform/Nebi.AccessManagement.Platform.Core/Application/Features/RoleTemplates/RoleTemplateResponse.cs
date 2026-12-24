namespace Nebi.AccessManagement.Platform.Core.Application.Features.RoleTemplates;

/// <summary>One Default Role template: what a product ships, before any organization has a copy.</summary>
public sealed record RoleTemplateResponse(
    string TemplateRoleId,
    string ProductId,
    string Name,
    IReadOnlyList<string> PermissionKeys);
