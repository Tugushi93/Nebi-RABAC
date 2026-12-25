using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationAdministrators.RevokeOrganizationAdministrator;

/// <summary>Removes somebody Organization Administrator authority.</summary>
public sealed class RevokeOrganizationAdministratorHandler
{
    private readonly PlatformGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public RevokeOrganizationAdministratorHandler(PlatformGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult Handle(string actorId, string organizationId, string userId, string? correlationId)
    {
        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return guard;
        }

        var view = guard.Value!;

        if (view.FindOrganization(organizationId) is null)
        {
            return OperationResult.NotFound("Organization", organizationId);
        }

        if (!OrganizationDescription.AdministratorUserIds(view, organizationId)
                .Contains(userId, StringComparer.OrdinalIgnoreCase))
        {
            return OperationResult.NotFound("Organization administrator", userId);
        }

        return _store.Commit(
            PlatformGuard.Context(actorId, organizationId, AdministrativePermissions.AccessProductId, correlationId),
            draft =>
            {
                // Only the group membership goes. The organization membership, the group, its
                // assignment and the role all stay: the user still belongs to the organization,
                // and the other administrators hold their access through the same group.
                var membershipIds = draft.OrganizationMemberships
                    .Where(candidate =>
                        Identifiers.Same(candidate.UserId, userId) &&
                        Identifiers.Same(candidate.OrganizationId, organizationId))
                    .Select(candidate => candidate.MembershipId)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                var removed = draft.GroupMemberships.RemoveAll(link =>
                    membershipIds.Contains(link.OrganizationMembershipId) &&
                    OrganizationDescription.IsAdministratorGroup(draft, link.GroupId, organizationId));

                return removed == 0
                    ? MutationOutcome.Rejected(OperationResult.NotFound("Organization administrator", userId))
                    : MutationOutcome.Changed(new AuditEntry(
                        "organization.administrator.revoked",
                        nameof(GroupMembership),
                        OrganizationDescription.AdministratorGroupId(organizationId),
                        PreviousValue: userId));
            });
    }
}
