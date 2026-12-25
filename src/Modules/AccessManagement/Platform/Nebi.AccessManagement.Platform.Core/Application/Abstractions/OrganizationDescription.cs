using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations;

namespace Nebi.AccessManagement.Platform.Core.Application.Abstractions;

/// <summary>How an organization, and the people who administer it, are presented.</summary>
/// <remarks>
/// Shared by the organization slices because they all answer with the same shape. It is a
/// projection and nothing more: it reads a view and holds no policy of its own.
/// </remarks>
internal static class OrganizationDescription
{
    public static PlatformOrganizationResponse Describe(AccessConfigurationView view, Organization organization)
    {
        var enabled = view
            .GetOrganizationProducts(organization.OrganizationId)
            .Where(link => link.Status == EntityStatus.Active)
            .Select(link => link.ProductId)
            .OrderBy(productId => productId, StringComparer.Ordinal)
            .ToArray();

        return new PlatformOrganizationResponse(
            organization.OrganizationId,
            organization.Name,
            organization.Status.ToString(),
            enabled,
            AdministratorUserIds(view, organization.OrganizationId));
    }

    /// <summary>
    /// The users who hold the Organization Administrator role of one organization.
    /// </summary>
    /// <remarks>
    /// Resolved through the role template rather than through a group name, so an organization
    /// whose administrator group was created by the seed under a different identifier is still
    /// reported correctly.
    /// </remarks>
    public static IReadOnlyList<string> AdministratorUserIds(AccessConfigurationView view, string organizationId)
    {
        var roleIds = view
            .GetRolesOfOrganization(organizationId)
            .Where(role => Identifiers.Same(role.TemplateRoleId, AdministrativePermissions.OrganizationAdministratorTemplateId))
            .Select(role => role.RoleId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (roleIds.Count == 0)
        {
            return [];
        }

        return
        [
            .. view.Tables.Assignments
                .Where(assignment => roleIds.Contains(assignment.RoleId))
                .SelectMany(assignment => view.GetGroupMembers(assignment.GroupId))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(userId => userId, StringComparer.Ordinal)
        ];
    }

    public static string AdministratorGroupId(string organizationId) => $"grp-{organizationId}-access-admins";

    /// <summary>Whether a group is the one that carries the Organization Administrator role here.</summary>
    public static bool IsAdministratorGroup(AccessConfigurationDraft draft, string groupId, string organizationId)
    {
        var group = draft.Groups.FirstOrDefault(candidate => Identifiers.Same(candidate.GroupId, groupId));

        if (group is null || !Identifiers.Same(group.OrganizationId, organizationId))
        {
            return false;
        }

        var administratorRoleIds = draft.Roles
            .Where(role =>
                Identifiers.Same(role.OrganizationId, organizationId) &&
                Identifiers.Same(role.TemplateRoleId, AdministrativePermissions.OrganizationAdministratorTemplateId))
            .Select(role => role.RoleId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return draft.Assignments.Any(assignment =>
            Identifiers.Same(assignment.GroupId, groupId) && administratorRoleIds.Contains(assignment.RoleId));
    }
}
