namespace Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationAdministrators;

public sealed record OrganizationAdministratorResponse(
    string UserId,
    string DisplayName,
    string Status,
    bool ActiveOrganizationMember);
