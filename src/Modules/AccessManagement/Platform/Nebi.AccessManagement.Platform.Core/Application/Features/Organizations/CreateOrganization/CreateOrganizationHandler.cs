using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations;
using Nebi.AccessManagement.Platform.Core.Domain.Services;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.CreateOrganization;

/// <summary>
/// Registers an organization, and makes it administrable in the same commit.
/// </summary>
/// <remarks>
/// The access product is enabled and its Default roles are provisioned here, atomically. Without
/// that an organization would exist with no way to administer it, and the first administrator
/// could never be appointed: administration would depend on a business product subscription that
/// does not exist yet.
/// </remarks>
public sealed class CreateOrganizationHandler
{
    private readonly PlatformGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public CreateOrganizationHandler(PlatformGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<PlatformOrganizationResponse> Handle(
        string actorId,
        CreateOrganizationCommand command,
        string? correlationId)
    {
        ArgumentNullException.ThrowIfNull(command);

        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<PlatformOrganizationResponse>.From(guard);
        }

        if (string.IsNullOrWhiteSpace(command.Name))
        {
            return OperationResult<PlatformOrganizationResponse>.Invalid("An organization name is required.");
        }

        var view = guard.Value!;
        var organizationId = string.IsNullOrWhiteSpace(command.OrganizationId)
            ? "org-" + Guid.NewGuid().ToString("n")[..8]
            : command.OrganizationId.Trim();

        if (view.FindOrganization(organizationId) is not null)
        {
            return OperationResult<PlatformOrganizationResponse>.Conflict(
                $"An organization with identifier {organizationId} already exists.");
        }

        var organization = new Organization(organizationId, command.Name.Trim(), EntityStatus.Active);

        var commit = _store.Commit(
            PlatformGuard.Context(actorId, organizationId, AdministrativePermissions.AccessProductId, correlationId),
            draft =>
            {
                draft.Organizations.Add(organization);

                draft.OrganizationProducts.Add(new OrganizationProduct(
                    organizationId, AdministrativePermissions.AccessProductId, EntityStatus.Active));

                DefaultRoleProvisioning.Provision(draft, organizationId, AdministrativePermissions.AccessProductId);

                return MutationOutcome.Changed(new AuditEntry(
                    "organization.created", nameof(Organization), organizationId, NewValue: organization.Name));
            });

        if (!commit.Succeeded)
        {
            return OperationResult<PlatformOrganizationResponse>.From(commit);
        }

        return OperationResult<PlatformOrganizationResponse>.Success(
            OrganizationDescription.Describe(_store.Read(), organization));
    }
}
