using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.RenameOrganization;

/// <summary>Renames an organization. Renaming changes no access.</summary>
public sealed class RenameOrganizationHandler
{
    private readonly PlatformGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public RenameOrganizationHandler(PlatformGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<PlatformOrganizationResponse> Handle(
        string actorId,
        string organizationId,
        RenameOrganizationCommand command,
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

        var existing = guard.Value!.FindOrganization(organizationId);
        if (existing is null)
        {
            return OperationResult<PlatformOrganizationResponse>.NotFound("Organization", organizationId);
        }

        var updated = existing with { Name = command.Name.Trim() };

        var commit = OrganizationWriter.Replace(_store, actorId, organizationId, updated, correlationId, new AuditEntry(
            "organization.updated", nameof(Organization), organizationId, existing.Name, updated.Name));

        return commit.Succeeded
            ? OperationResult<PlatformOrganizationResponse>.Success(
                OrganizationDescription.Describe(_store.Read(), updated))
            : OperationResult<PlatformOrganizationResponse>.From(commit);
    }
}
