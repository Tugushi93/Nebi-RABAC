using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.GetOrganization;

/// <summary>One organization, with its enabled products and its administrators.</summary>
public sealed class GetOrganizationHandler
{
    private readonly PlatformGuard _guard;

    public GetOrganizationHandler(PlatformGuard guard) => _guard = guard;

    public OperationResult<PlatformOrganizationResponse> Handle(string actorId, string organizationId)
    {
        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<PlatformOrganizationResponse>.From(guard);
        }

        var view = guard.Value!;
        var organization = view.FindOrganization(organizationId);

        return organization is null
            ? OperationResult<PlatformOrganizationResponse>.NotFound("Organization", organizationId)
            : OperationResult<PlatformOrganizationResponse>.Success(OrganizationDescription.Describe(view, organization));
    }
}
