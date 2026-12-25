using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.GetAdministrableOrganizations;

/// <summary>
/// The organizations the actor can administer.
/// </summary>
/// <remarks>
/// The list is filtered to the organizations where the actor actually holds the directory read
/// permission. An administrator of one organization therefore cannot enumerate the others, which
/// is the organization boundary applied to the administrative surface itself.
/// </remarks>
public sealed class GetAdministrableOrganizationsHandler
{
    private readonly IAccessConfigurationStore _store;
    private readonly IAdministrativeAuthorizer _authorizer;

    public GetAdministrableOrganizationsHandler(IAccessConfigurationStore store, IAdministrativeAuthorizer authorizer)
    {
        _store = store;
        _authorizer = authorizer;
    }

    public OperationResult<IReadOnlyList<OrganizationResponse>> Handle(string actorId)
    {
        if (string.IsNullOrWhiteSpace(actorId))
        {
            return OperationResult<IReadOnlyList<OrganizationResponse>>.Failure(
                OperationErrorCodes.Unauthenticated, "The request carried no authenticated actor.");
        }

        var organizations = _store.Read().Organizations
            .Where(organization => _authorizer.Authorize(new AdministrativeAction(
                actorId,
                organization.OrganizationId,
                AdministrativePermissions.AccessProductId,
                AdministrativePermissions.DirectoryRead)).Succeeded)
            .OrderBy(organization => organization.OrganizationId, StringComparer.Ordinal)
            .Select(organization => new OrganizationResponse(
                organization.OrganizationId, organization.Name, organization.Status.ToString()))
            .ToArray();

        return OperationResult<IReadOnlyList<OrganizationResponse>>.Success(organizations);
    }
}
