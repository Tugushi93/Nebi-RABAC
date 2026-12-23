using Nebi.AccessManagement.Core.Domain;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.PublicContracts;

namespace Nebi.AccessManagement.Core.Application.Features.Platform;

/// <summary>
/// Who administers an organization. Platform authority only.
/// </summary>
/// <remarks>
/// <para>
/// Appointment is deliberately not an ordinary group or role operation. The access product is
/// refused to organization administrators by <c>AccessContextGuard</c>, so the only way into
/// this is here — which is what stops an organization administrator from appointing another, or
/// from granting themselves the administrative permission they are missing.
/// </para>
/// <para>
/// <b>Identity boundary.</b> This does not create users and does not grant organization
/// membership. Both are owned by the identity and HR systems and arrive in the access
/// configuration; an appointment therefore requires an existing user with an existing active
/// membership, and says so plainly when one is missing rather than quietly creating it.
/// </para>
/// </remarks>
internal sealed class OrganizationAdministratorHandler
{
    private readonly PlatformGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public OrganizationAdministratorHandler(PlatformGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<IReadOnlyList<OrganizationAdministratorResponse>> List(string actorId, string organizationId)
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

        var administrators = AdministratorUserIds(view, organizationId)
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

    public OperationResult Assign(string actorId, string organizationId, string userId, string? correlationId)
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

        var groupId = AdministratorGroupId(organizationId);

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

                // The administrator group, its grant and the membership are created on demand and
                // only once, so appointing the second administrator reuses the first one's group.
                if (!draft.Groups.Any(group => Same(group.GroupId, groupId)))
                {
                    draft.Groups.Add(new Group(
                        groupId,
                        "Organization Administrators",
                        AdministrativePermissions.AccessProductId,
                        organizationId));
                }

                if (!draft.GroupRoles.Any(grant => Same(grant.GroupId, groupId) && Same(grant.RoleId, role.RoleId)))
                {
                    draft.GroupRoles.Add(new GroupRole("grant-" + groupId, groupId, role.RoleId));
                }

                if (draft.UserGroups.Any(link => Same(link.UserId, userId) && Same(link.GroupId, groupId)))
                {
                    return MutationOutcome.Rejected(OperationResult.Conflict(
                        $"User {userId} is already an administrator of organization {organizationId}."));
                }

                draft.UserGroups.Add(new UserGroup(userId, groupId));

                return MutationOutcome.Changed(new AuditEntry(
                    "organization.administrator.assigned", nameof(UserGroup), groupId, NewValue: userId));
            });
    }

    public OperationResult Revoke(string actorId, string organizationId, string userId, string? correlationId)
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

        if (!AdministratorUserIds(view, organizationId).Contains(userId, StringComparer.OrdinalIgnoreCase))
        {
            return OperationResult.NotFound("Organization administrator", userId);
        }

        return _store.Commit(
            PlatformGuard.Context(actorId, organizationId, AdministrativePermissions.AccessProductId, correlationId),
            draft =>
            {
                // Only the membership goes. The group, its grant and the role stay, because the
                // other administrators of this organization hold their access through them.
                var removed = draft.UserGroups.RemoveAll(link =>
                    Same(link.UserId, userId) && IsAdministratorGroup(draft, link.GroupId, organizationId));

                return removed == 0
                    ? MutationOutcome.Rejected(OperationResult.NotFound("Organization administrator", userId))
                    : MutationOutcome.Changed(new AuditEntry(
                        "organization.administrator.revoked",
                        nameof(UserGroup),
                        AdministratorGroupId(organizationId),
                        PreviousValue: userId));
            });
    }

    /// <summary>
    /// The users who hold the Organization Administrator role of one organization.
    /// </summary>
    /// <remarks>
    /// Resolved through the role's template rather than through a group name, so an organization
    /// whose administrator group was created by the seed under a different identifier is still
    /// reported correctly.
    /// </remarks>
    internal static IReadOnlyList<string> AdministratorUserIds(AccessConfigurationView view, string organizationId)
    {
        var roleIds = view
            .GetRolesOfOrganization(organizationId)
            .Where(role => Same(role.TemplateRoleId, AdministrativePermissions.OrganizationAdministratorTemplateId))
            .Select(role => role.RoleId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (roleIds.Count == 0)
        {
            return [];
        }

        return
        [
            .. view.Tables.GroupRoles
                .Where(grant => roleIds.Contains(grant.RoleId))
                .SelectMany(grant => view.GetGroupMembers(grant.GroupId))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(userId => userId, StringComparer.Ordinal)
        ];
    }

    internal static string AdministratorGroupId(string organizationId) => $"grp-{organizationId}-access-admins";

    private static bool IsAdministratorGroup(AccessConfigurationDraft draft, string groupId, string organizationId)
    {
        var group = draft.Groups.FirstOrDefault(candidate => Same(candidate.GroupId, groupId));

        if (group is null || !Same(group.OrganizationId, organizationId))
        {
            return false;
        }

        var administratorRoleIds = draft.Roles
            .Where(role =>
                Same(role.OrganizationId, organizationId) &&
                Same(role.TemplateRoleId, AdministrativePermissions.OrganizationAdministratorTemplateId))
            .Select(role => role.RoleId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return draft.GroupRoles.Any(grant =>
            Same(grant.GroupId, groupId) && administratorRoleIds.Contains(grant.RoleId));
    }

    private static bool Same(string? left, string? right)
        => left is not null && right is not null && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
