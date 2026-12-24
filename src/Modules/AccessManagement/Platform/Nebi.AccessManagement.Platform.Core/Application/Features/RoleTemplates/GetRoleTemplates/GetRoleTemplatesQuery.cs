namespace Nebi.AccessManagement.Platform.Core.Application.Features.RoleTemplates.GetRoleTemplates;

/// <param name="ProductId">Optional filter. Null means every product.</param>
public sealed record GetRoleTemplatesQuery(string? ProductId);
