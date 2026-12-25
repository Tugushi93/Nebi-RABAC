using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;

namespace Nebi.AccessManagement.MockData.Domain;

/// <summary>
/// A working copy of the access configuration, used inside one commit.
/// </summary>
/// <remarks>
/// <para>
/// A use case receives a draft, edits it, and the store validates and publishes it. The draft is
/// never shared: it is created from the current tables, edited by exactly one commit under the
/// store's lock, and discarded if validation refuses it. Nothing a reader holds can see a draft.
/// </para>
/// <para>
/// This is where the "validate before publishing" rule lives. A refused draft leaves the
/// published configuration untouched, so a half-applied change is not representable.
/// </para>
/// </remarks>
public sealed class AccessConfigurationDraft
{
    public AccessConfigurationDraft(AccessConfigurationTables tables)
    {
        ArgumentNullException.ThrowIfNull(tables);

        Revision = tables.Revision;
        Users = [.. tables.Users];
        Organizations = [.. tables.Organizations];
        OrganizationMemberships = [.. tables.OrganizationMemberships];
        Products = [.. tables.Products];
        Groups = [.. tables.Groups];
        GroupMemberships = [.. tables.GroupMemberships];
        Roles = [.. tables.Roles];
        Assignments = [.. tables.Assignments];
        Permissions = [.. tables.Permissions];
        RolePermissions = [.. tables.RolePermissions];
        OrganizationProducts = [.. tables.OrganizationProducts];
        RoleTemplates = [.. tables.RoleTemplates];
        RoleTemplatePermissions = [.. tables.RoleTemplatePermissions];
        PlatformAdministrators = [.. tables.PlatformAdministrators];
        AssignmentScopes = [.. tables.AssignmentScopes];
        Departments = [.. tables.Departments];
        DirectoryGroups = [.. tables.DirectoryGroups];
        DirectoryGroupMembers = [.. tables.DirectoryGroupMembers];
        Employees = [.. tables.Employees];
        Brands = [.. tables.Brands];
        OrganizationProductBrands = [.. tables.OrganizationProductBrands];
        AuditRecords = [.. tables.AuditRecords];
    }

    public long Revision { get; }

    public List<User> Users { get; }

    public List<Organization> Organizations { get; }

    public List<OrganizationMembership> OrganizationMemberships { get; }

    public List<Product> Products { get; }

    public List<Group> Groups { get; }

    public List<GroupMembership> GroupMemberships { get; }

    public List<Role> Roles { get; }

    public List<Assignment> Assignments { get; }

    public List<Permission> Permissions { get; }

    public List<RolePermission> RolePermissions { get; }

    public List<OrganizationProduct> OrganizationProducts { get; }

    public List<RoleTemplate> RoleTemplates { get; }

    public List<RoleTemplatePermission> RoleTemplatePermissions { get; }

    public List<PlatformAdministrator> PlatformAdministrators { get; }

    public List<AssignmentScope> AssignmentScopes { get; }

    public List<Department> Departments { get; }

    public List<DirectoryGroup> DirectoryGroups { get; }

    public List<DirectoryGroupMember> DirectoryGroupMembers { get; }

    public List<Employee> Employees { get; }

    public List<Brand> Brands { get; }

    public List<OrganizationProductBrand> OrganizationProductBrands { get; }

    public List<AuditRecord> AuditRecords { get; }

    public AccessConfigurationTables ToTables(long revision) => new()
    {
        Revision = revision,
        Users = Users,
        Organizations = Organizations,
        OrganizationMemberships = OrganizationMemberships,
        Products = Products,
        Groups = Groups,
        GroupMemberships = GroupMemberships,
        Roles = Roles,
        Assignments = Assignments,
        Permissions = Permissions,
        RolePermissions = RolePermissions,
        OrganizationProducts = OrganizationProducts,
        RoleTemplates = RoleTemplates,
        RoleTemplatePermissions = RoleTemplatePermissions,
        PlatformAdministrators = PlatformAdministrators,
        AssignmentScopes = AssignmentScopes,
        Departments = Departments,
        DirectoryGroups = DirectoryGroups,
        DirectoryGroupMembers = DirectoryGroupMembers,
        Employees = Employees,
        Brands = Brands,
        OrganizationProductBrands = OrganizationProductBrands,
        AuditRecords = AuditRecords
    };
}
