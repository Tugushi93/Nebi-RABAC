using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.Core.Application;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.Domain.Services;
using Nebi.AccessManagement.Core.PublicContracts;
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
