namespace Nebi.AccessManagement.Platform.Core.Application.Features.Audit.GetPlatformAudit;

/// <param name="OrganizationId">Optional filter. Null means every organization, and none.</param>
/// <param name="ProductId">Optional filter. Null means every product, and none.</param>
/// <param name="Take">Optional. Defaults to 100 and is clamped to 1..500.</param>
public sealed record GetPlatformAuditQuery(string? OrganizationId, string? ProductId, int? Take);
