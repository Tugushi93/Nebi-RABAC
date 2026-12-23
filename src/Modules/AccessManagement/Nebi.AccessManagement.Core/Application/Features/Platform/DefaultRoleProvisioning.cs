using Nebi.AccessManagement.Core.Domain;
using Nebi.AccessManagement.Core.Domain.Entities;

namespace Nebi.AccessManagement.Core.Application.Features.Platform;

/// <summary>
/// Copies a product's Default Role templates into roles owned by one organization.
/// </summary>
/// <remarks>
/// <para>
/// Templates are configuration; the roles produced here are ordinary authorization roles the
/// organization owns and may customise. The copy happens once, when the product is enabled, and
/// is never repeated: provisioning finds an existing instance by its
/// <see cref="Role.TemplateRoleId"/>, so re-enabling a product restores access without resetting
/// a single permission an administrator changed.
/// </para>
/// <para>
/// Nothing here reads a template at decision time, and no group can be pointed at one. That
/// separation is what keeps a platform-wide template edit from silently changing what an
/// organization's users may do.
/// </para>
/// </remarks>
internal static class DefaultRoleProvisioning
{
    private const string TemplatePrefix = "tmpl-";

    /// <summary>
    /// The identifier a newly provisioned Default role gets.
    /// </summary>
    /// <remarks>
    /// Derived rather than generated, so an operator reading an audit record or a decision's
    /// <c>via</c> list can see at a glance which organization and which template a role came
    /// from. Existing instances are found by <see cref="Role.TemplateRoleId"/>, not by this, so
    /// a seed that chose different identifiers is still recognised.
    /// </remarks>
    public static string RoleIdFor(string organizationId, string templateRoleId)
    {
        var suffix = templateRoleId.StartsWith(TemplatePrefix, StringComparison.OrdinalIgnoreCase)
            ? templateRoleId[TemplatePrefix.Length..]
            : templateRoleId;

        return $"role-{organizationId}-{suffix}";
    }

    /// <summary>
    /// Provisions every missing Default role of one product for one organization, in the draft.
    /// </summary>
    /// <returns>The identifiers of the roles actually created. Empty when all of them already existed.</returns>
    public static IReadOnlyList<string> Provision(
        AccessConfigurationDraft draft,
        string organizationId,
        string productId)
    {
        var created = new List<string>();

        var templates = draft.RoleTemplates
            .Where(template => Same(template.ProductId, productId))
            .OrderBy(template => template.TemplateRoleId, StringComparer.Ordinal);

        foreach (var template in templates)
        {
            // Idempotent by design. Repeated activation must not duplicate a role, and
            // re-enabling a disabled product must not reset a customised one.
            var existing = draft.Roles.Any(role =>
                Same(role.OrganizationId, organizationId) &&
                Same(role.TemplateRoleId, template.TemplateRoleId));

            if (existing)
            {
                continue;
            }

            var roleId = Unique(draft, RoleIdFor(organizationId, template.TemplateRoleId));

            draft.Roles.Add(new Role(
                roleId,
                template.Name,
                productId,
                organizationId,
                RoleType.Default,
                template.TemplateRoleId));

            foreach (var key in draft.RoleTemplatePermissions
                         .Where(link => Same(link.TemplateRoleId, template.TemplateRoleId))
                         .Select(link => link.PermissionKey))
            {
                draft.RolePermissions.Add(new RolePermission(roleId, key));
            }

            created.Add(roleId);
        }

        return created;
    }

    /// <summary>
    /// The role that makes its holders Organization Administrators of one organization.
    /// </summary>
    /// <remarks>
    /// Found by template rather than by name or identifier, so it survives renaming and so the
    /// seed and freshly provisioned organizations are handled by the same code.
    /// </remarks>
    public static Role? FindOrganizationAdministratorRole(
        AccessConfigurationDraft draft,
        string organizationId,
        string administratorTemplateId)
        => draft.Roles.FirstOrDefault(role =>
            Same(role.OrganizationId, organizationId) &&
            Same(role.TemplateRoleId, administratorTemplateId));

    private static string Unique(AccessConfigurationDraft draft, string preferred)
    {
        if (!draft.Roles.Any(role => Same(role.RoleId, preferred)))
        {
            return preferred;
        }

        // Only reachable if an administrator created a Custom role with exactly the identifier
        // provisioning wanted. Rare, and better than failing the whole activation.
        return preferred + "-" + Guid.NewGuid().ToString("n")[..6];
    }

    private static bool Same(string? left, string? right)
        => left is not null && right is not null && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
