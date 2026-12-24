namespace Nebi.AccessManagement.Platform.Core.Application.Features.Organizations;

/// <summary>An organization as an organization administrator sees it.</summary>
public sealed record OrganizationResponse(string OrganizationId, string Name, string Status);

/// <summary>An organization as the platform tier sees it, with its products and administrators.</summary>
public sealed record PlatformOrganizationResponse(
    string OrganizationId,
    string Name,
    string Status,
    IReadOnlyList<string> EnabledProductIds,
    IReadOnlyList<string> AdministratorUserIds);
