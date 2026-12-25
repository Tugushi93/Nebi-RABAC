using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;

namespace Nebi.AccessManagement.Platform.Core.Application.Abstractions;

/// <summary>Replaces one organization row inside a commit.</summary>
/// <remarks>
/// Rename and status change differ only in what they set and what they audit, so the commit they
/// share lives here rather than being written twice with one of the two forgetting the
/// re-check inside the lock.
/// </remarks>
internal static class OrganizationWriter
{
    public static OperationResult Replace(
        IAccessConfigurationStore store,
        string actorId,
        string organizationId,
        Organization updated,
        string? correlationId,
        AuditEntry audit)
        => store.Commit(
            PlatformGuard.Context(actorId, organizationId, AdministrativePermissions.AccessProductId, correlationId),
            draft =>
            {
                var index = draft.Organizations.FindIndex(candidate =>
                    Identifiers.Same(candidate.OrganizationId, organizationId));

                if (index < 0)
                {
                    return MutationOutcome.Rejected(OperationResult.NotFound("Organization", organizationId));
                }

                draft.Organizations[index] = updated;
                return MutationOutcome.Changed(audit);
            });
}
