using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.SetOrganizationStatus;

/// <summary>
/// Enables or disables an organization.
/// </summary>
/// <remarks>
/// Disabling denies every decision in it immediately and deletes nothing, so enabling it again
/// restores exactly the access that was configured. Recovery is why a platform administrator is
/// allowed to administer a disabled organization at all.
/// </remarks>
public sealed class SetOrganizationStatusHandler
{
    private readonly PlatformGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public SetOrganizationStatusHandler(PlatformGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<PlatformOrganizationResponse> Handle(
        string actorId,
        string organizationId,
        SetOrganizationStatusCommand command,
        string? correlationId)
    {
        ArgumentNullException.ThrowIfNull(command);

        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<PlatformOrganizationResponse>.From(guard);
        }

        var existing = guard.Value!.FindOrganization(organizationId);
        if (existing is null)
        {
            return OperationResult<PlatformOrganizationResponse>.NotFound("Organization", organizationId);
        }

        var status = command.Enabled ? EntityStatus.Active : EntityStatus.Disabled;
        var updated = existing with { Status = status };

        var commit = OrganizationWriter.Replace(_store, actorId, organizationId, updated, correlationId, new AuditEntry(
            command.Enabled ? "organization.enabled" : "organization.disabled",
            nameof(Organization),
            organizationId,
            existing.Status.ToString(),
            status.ToString()));

        return commit.Succeeded
            ? OperationResult<PlatformOrganizationResponse>.Success(
                OrganizationDescription.Describe(_store.Read(), updated))
            : OperationResult<PlatformOrganizationResponse>.From(commit);
    }
}
