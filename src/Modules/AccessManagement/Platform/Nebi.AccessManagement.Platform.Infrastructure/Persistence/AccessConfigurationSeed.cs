using Nebi.AccessManagement.Platform.Core.Application.Integrations;
using Nebi.AccessManagement.Core.PublicContracts;

namespace Nebi.AccessManagement.Platform.Infrastructure.Persistence;

/// <summary>
/// Composes the development and testing configuration from the platform's own rows and whatever
/// the registered product modules contribute.
/// </summary>
/// <remarks>
/// <para>
/// The platform names no product. It owns the organizations, the users, their memberships, the
/// platform administrators and the <c>access</c> product; each product module owns its own
/// catalogue, roles, groups and assignments and hands them over through
/// <see cref="IAccessConfigurationSeedContribution"/>. A deployment without a product has no
/// rows for it, because nothing contributed them.
/// </para>
/// <para>
/// Every identifier is written out by whoever owns it. Nothing is generated, randomised or
/// derived from the clock, so the same request produces the same decision on every run.
/// </para>
/// <para>
/// This is development and test data. It is not a production provisioning mechanism, and a
/// production deployment must start from a real store rather than from here.
/// </para>
/// </remarks>
public static class AccessConfigurationSeed
{
    public static AccessConfigurationTables Compose(IEnumerable<IAccessConfigurationSeedContribution> contributions)
    {
        ArgumentNullException.ThrowIfNull(contributions);

        // Products first, platform last, in registration order. The order within a table is not
        // significant to any reader, every one of which looks up by key or sorts, but keeping it
        // stable keeps a diff of two seeds readable.
        var parts = contributions.Select(contribution => contribution.Tables).Append(PlatformSeedData.Tables).ToArray();

        return new AccessConfigurationTables
        {
            Revision = 0,
            Organizations = [.. parts.SelectMany(part => part.Organizations)],
            Users = [.. parts.SelectMany(part => part.Users)],
            PlatformAdministrators = [.. parts.SelectMany(part => part.PlatformAdministrators)],
            OrganizationMemberships = [.. parts.SelectMany(part => part.OrganizationMemberships)],
            Products = [.. parts.SelectMany(part => part.Products)],
            Permissions = [.. parts.SelectMany(part => part.Permissions)],
            RoleTemplates = [.. parts.SelectMany(part => part.RoleTemplates)],
            RoleTemplatePermissions = [.. parts.SelectMany(part => part.RoleTemplatePermissions)],
            OrganizationProducts = [.. parts.SelectMany(part => part.OrganizationProducts)],
            Roles = [.. parts.SelectMany(part => part.Roles)],
            RolePermissions = [.. parts.SelectMany(part => part.RolePermissions)],
            Groups = [.. parts.SelectMany(part => part.Groups)],
            GroupMemberships = [.. parts.SelectMany(part => part.GroupMemberships)],
            Assignments = [.. parts.SelectMany(part => part.Assignments)],
            AssignmentScopes = [.. parts.SelectMany(part => part.AssignmentScopes)],
            Departments = [.. parts.SelectMany(part => part.Departments)],
            Employees = [.. parts.SelectMany(part => part.Employees)],
            DirectoryGroups = [.. parts.SelectMany(part => part.DirectoryGroups)],
            DirectoryGroupMembers = [.. parts.SelectMany(part => part.DirectoryGroupMembers)],
            Brands = [.. parts.SelectMany(part => part.Brands)],
            OrganizationProductBrands = [.. parts.SelectMany(part => part.OrganizationProductBrands)],
            AuditRecords = [.. parts.SelectMany(part => part.AuditRecords)]
        };
    }
}
