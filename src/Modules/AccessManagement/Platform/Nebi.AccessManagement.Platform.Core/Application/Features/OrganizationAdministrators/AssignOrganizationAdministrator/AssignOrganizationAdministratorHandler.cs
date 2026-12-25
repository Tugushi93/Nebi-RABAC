using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Domain.Services;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationAdministrators.AssignOrganizationAdministrator;

/// <summary>
/// Appoints an Organization Administrator.
/// </summary>
/// <remarks>
/// <para>
/// Appointment is deliberately not an ordinary group or role operation. The access product is
/// refused to organization administrators by <c>AccessContextGuard</c>, so the only way into this
/// is here, which is what stops an organization administrator from appointing another, or from
/// granting themselves the administrative permission they are missing.
/// </para>
/// <para>
/// <b>Identity boundary.</b> This does not create users and does not create organization
/// membership. Both are owned by the identity and HR systems and arrive in the access
/// configuration; an appointment therefore requires an existing user with an existing active
/// membership, and says so plainly when one is missing rather than quietly creating it.
/// </para>
/// </remarks>
public sealed class AssignOrganizationAdministratorHandler
{
    private readonly PlatformGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public AssignOrganizationAdministratorHandler(PlatformGuard guard, IAccessConfigurationStore store)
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

        var user = view.FindUser(userId);
        if (user is null)
        {
            return OperationResult.NotFound("User", userId);
        }

        if (user.Status != EntityStatus.Active)
        {
            return OperationResult.Invalid($"User {userId} is disabled and cannot be appointed an administrator.");
        }

        // The integration dependency, surfaced rather than worked around. Membership is owned by
        // the identity system; this API reads it and never writes it.
        if (!view.IsActiveMember(userId, organizationId))
        {
            return OperationResult.Invalid(
                $"User {userId} has no active membership of organization {organizationId}. Organization " +
                "membership is owned by the identity system and cannot be created here; provision the " +
                "membership there first.");
        }

        var groupId = OrganizationDescription.AdministratorGroupId(organizationId);

        return _store.Commit(
            PlatformGuard.Context(actorId, organizationId, AdministrativePermissions.AccessProductId, correlationId),
            draft =>
            {
                var role = DefaultRoleProvisioning.FindOrganizationAdministratorRole(
                    draft, organizationId, AdministrativePermissions.OrganizationAdministratorTemplateId);

                if (role is null)
                {
                    // Only reachable if the access product was never enabled for this
                    // organization, which organization creation does in the same commit.
                    return MutationOutcome.Rejected(OperationResult.Conflict(
                        $"Organization {organizationId} has no Organization Administrator role. Enable the " +
                        $"'{AdministrativePermissions.AccessProductId}' product for it first."));
                }

                // The administrator group, its assignment and the membership are created on
                // demand and only once, so appointing the second administrator reuses the group
                // the first one is in.
                if (!draft.Groups.Any(group => Identifiers.Same(group.GroupId, groupId)))
                {
                    draft.Groups.Add(new Group(
                        groupId,
                        "Organization Administrators",
                        AdministrativePermissions.AccessProductId,
                        organizationId));
                }

                if (!draft.Assignments.Any(assignment =>
                        Identifiers.Same(assignment.GroupId, groupId) && Identifiers.Same(assignment.RoleId, role.RoleId)))
                {
                    draft.Assignments.Add(new Assignment("assignment-" + groupId, organizationId, groupId, role.RoleId));
                }

                // The membership of this organization is what goes in the group. It was proved to
                // exist above: appointing somebody who does not belong here is refused there.
                var membership = draft.OrganizationMemberships.FirstOrDefault(candidate =>
                    Identifiers.Same(candidate.UserId, userId) && Identifiers.Same(candidate.OrganizationId, organizationId));

                if (membership is null)
                {
                    return MutationOutcome.Rejected(OperationResult.Invalid(
                        $"User {userId} has no membership of organization {organizationId}."));
                }

                if (draft.GroupMemberships.Any(link =>
                        Identifiers.Same(link.OrganizationMembershipId, membership.MembershipId) &&
                        Identifiers.Same(link.GroupId, groupId)))
                {
                    return MutationOutcome.Rejected(OperationResult.Conflict(
                        $"User {userId} is already an administrator of organization {organizationId}."));
                }

                draft.GroupMemberships.Add(new GroupMembership(membership.MembershipId, groupId));

                return MutationOutcome.Changed(new AuditEntry(
                    "organization.administrator.assigned", nameof(GroupMembership), groupId, NewValue: userId));
            });
    }
}
