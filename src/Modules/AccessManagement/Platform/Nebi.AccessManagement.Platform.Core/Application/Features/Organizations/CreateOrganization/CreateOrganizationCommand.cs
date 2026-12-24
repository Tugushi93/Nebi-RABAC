namespace Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.CreateOrganization;

/// <param name="OrganizationId">Optional. Generated when omitted.</param>
public sealed record CreateOrganizationCommand(string Name, string? OrganizationId = null);
