using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationAdministrators;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationAdministrators.GetOrganizationAdministrators;

/// <summary>Who administers one organization.</summary>
public sealed class GetOrganizationAdministratorsHandler
{
    private readonly PlatformGuard _guard;

    public GetOrganizationAdministratorsHandler(PlatformGuard guard) => _guard = guard;

    public OperationResult<IReadOnlyList<OrganizationAdministratorResponse>> Handle(string actorId, string organizationId)
    {
        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<IReadOnlyList<OrganizationAdministratorResponse>>.From(guard);
        }

        var view = guard.Value!;

        if (view.FindOrganization(organizationId) is null)
        {
            return OperationResult<IReadOnlyList<OrganizationAdministratorResponse>>.NotFound("Organization", organizationId);
        }

        var administrators = OrganizationDescription.AdministratorUserIds(view, organizationId)
            .Select(userId =>
            {
                var user = view.FindUser(userId);

                return new OrganizationAdministratorResponse(
                    userId,
                    user?.DisplayName ?? userId,
                    user?.Status.ToString() ?? "Unknown",
                    view.IsActiveMember(userId, organizationId));
            })
            .ToArray();

        return OperationResult<IReadOnlyList<OrganizationAdministratorResponse>>.Success(administrators);
    }
}
