using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.Core.Application;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.Domain.Services;
using Nebi.AccessManagement.Core.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.GetOrganizations;

/// <summary>Every organization on the platform.</summary>
/// <remarks>
/// Unfiltered: the whole point of the platform tier is that it is not scoped to one organization.
/// The organization-scoped list stays filtered.
/// </remarks>
public sealed class GetOrganizationsHandler
{
    private readonly PlatformGuard _guard;

    public GetOrganizationsHandler(PlatformGuard guard) => _guard = guard;

    public OperationResult<IReadOnlyList<PlatformOrganizationResponse>> Handle(string actorId)
    {
        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<IReadOnlyList<PlatformOrganizationResponse>>.From(guard);
        }

        var view = guard.Value!;

        var organizations = view.Organizations
            .OrderBy(organization => organization.OrganizationId, StringComparer.Ordinal)
            .Select(organization => OrganizationDescription.Describe(view, organization))
            .ToArray();

        return OperationResult<IReadOnlyList<PlatformOrganizationResponse>>.Success(organizations);
    }
}
