using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.CRM.Core.Domain;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.CRM.Core.Domain.Catalog;
using static Nebi.AccessManagement.CRM.Core.Domain.Catalog.CrmPermissionCatalog;

namespace Nebi.AccessManagement.CRM.Infrastructure.Seed;

/// <summary>
/// Everything in the development seed that belongs to CRM.
/// </summary>
/// <remarks>
/// CRM is Standard RBAC, so there are no scope rows and no reference data: the whole product is
/// permissions, roles, groups and assignments. That absence is the product shape, not an omission.
/// </remarks>
public static class CrmSeedData
{
    public const string ProductId = CrmProduct.Id;

    public static IReadOnlyList<Product> Products =>
    [
        new Product(ProductId, "Nebi CRM", AuthorizationMode.StandardRbac, EntityStatus.Active)
    ];

    public static IReadOnlyList<Permission> Permissions =>
    [
        new Permission(CustomerList, ProductId, ScopeDimension.None, EntityStatus.Active),
        new Permission(CustomerRead, ProductId, ScopeDimension.None, EntityStatus.Active),
        new Permission(CustomerCreate, ProductId, ScopeDimension.None, EntityStatus.Active),
        new Permission(CustomerUpdate, ProductId, ScopeDimension.None, EntityStatus.Active)
    ];

    public static IReadOnlyList<RoleTemplate> RoleTemplates =>
    [
        new RoleTemplate(CrmDefaultRoleTemplates.Administrator, ProductId, "CRM Administrator"),
        new RoleTemplate(CrmDefaultRoleTemplates.Operator, ProductId, "CRM Operator")
    ];

    public static IReadOnlyList<RoleTemplatePermission> RoleTemplatePermissions =>
    [
        new RoleTemplatePermission(CrmDefaultRoleTemplates.Administrator, CustomerList),
        new RoleTemplatePermission(CrmDefaultRoleTemplates.Administrator, CustomerRead),
        new RoleTemplatePermission(CrmDefaultRoleTemplates.Administrator, CustomerCreate),
        new RoleTemplatePermission(CrmDefaultRoleTemplates.Administrator, CustomerUpdate),

        new RoleTemplatePermission(CrmDefaultRoleTemplates.Operator, CustomerList),
        new RoleTemplatePermission(CrmDefaultRoleTemplates.Operator, CustomerRead)
    ];

    public static IReadOnlyList<OrganizationProduct> OrganizationProducts =>
    [
        new OrganizationProduct("org-a", ProductId, EntityStatus.Active),
        new OrganizationProduct("org-b", ProductId, EntityStatus.Active)
    ];

    public static IReadOnlyList<Role> Roles =>
    [
        new Role("role-a-crm-administrator", "CRM Administrator", ProductId, "org-a", RoleType.Default, CrmDefaultRoleTemplates.Administrator),
        new Role("role-a-crm-operator", "CRM Operator", ProductId, "org-a", RoleType.Default, CrmDefaultRoleTemplates.Operator),

        // A Custom role of org-a. The same name exists in org-b with a different permission set;
        // the two are independent.
        new Role("role-a-crm-sales-manager", "Sales Manager", ProductId, "org-a", RoleType.Custom),

        new Role("role-b-crm-administrator", "CRM Administrator", ProductId, "org-b", RoleType.Default, CrmDefaultRoleTemplates.Administrator),
        new Role("role-b-crm-operator", "CRM Operator", ProductId, "org-b", RoleType.Default, CrmDefaultRoleTemplates.Operator),

        new Role("role-b-crm-sales-manager", "Sales Manager", ProductId, "org-b", RoleType.Custom)
    ];

    public static IReadOnlyList<RolePermission> RolePermissions =>
    [
        new RolePermission("role-a-crm-administrator", CustomerList),
        new RolePermission("role-a-crm-administrator", CustomerRead),
        new RolePermission("role-a-crm-administrator", CustomerCreate),
        new RolePermission("role-a-crm-administrator", CustomerUpdate),

        new RolePermission("role-a-crm-operator", CustomerList),
        new RolePermission("role-a-crm-operator", CustomerRead),

        // The Sales Manager of org-a: read, create and update.
        new RolePermission("role-a-crm-sales-manager", CustomerRead),
        new RolePermission("role-a-crm-sales-manager", CustomerCreate),
        new RolePermission("role-a-crm-sales-manager", CustomerUpdate),

        new RolePermission("role-b-crm-administrator", CustomerList),
        new RolePermission("role-b-crm-administrator", CustomerRead),
        new RolePermission("role-b-crm-administrator", CustomerCreate),
        new RolePermission("role-b-crm-administrator", CustomerUpdate),

        new RolePermission("role-b-crm-operator", CustomerList),
        new RolePermission("role-b-crm-operator", CustomerRead),

        // The Sales Manager of org-b carries a DIFFERENT set from the one in org-a: same name,
        // independent role, and neither administrator can change the other.
        new RolePermission("role-b-crm-sales-manager", CustomerList),
        new RolePermission("role-b-crm-sales-manager", CustomerRead)
    ];

    public static IReadOnlyList<Group> Groups =>
    [
        new Group("grp-a-crm-admins", "CRM Administrators (A)", ProductId, "org-a"),
        new Group("grp-a-crm-operators", "CRM Operators (A)", ProductId, "org-a"),
        new Group("grp-b-crm-admins", "CRM Administrators (B)", ProductId, "org-b")
    ];

    public static IReadOnlyList<GroupMembership> GroupMemberships =>
    [
        new GroupMembership("mem-nino-a", "grp-a-crm-operators"),

        // Two groups in the same organization and product.
        new GroupMembership("mem-dato-a", "grp-a-crm-admins"),
        new GroupMembership("mem-dato-a", "grp-a-crm-operators"),
        new GroupMembership("mem-dato-b", "grp-b-crm-admins")
    ];

    public static IReadOnlyList<Assignment> Assignments =>
    [
        new Assignment("assignment-a-crm-admin", "org-a", "grp-a-crm-admins", "role-a-crm-administrator"),
        new Assignment("assignment-a-crm-operator", "org-a", "grp-a-crm-operators", "role-a-crm-operator"),
        new Assignment("assignment-b-crm-admin", "org-b", "grp-b-crm-admins", "role-b-crm-administrator")
    ];

    /// <summary>The CRM rows as one partial table set, for the composition root to hand to the platform.</summary>
    public static AccessConfigurationTables Tables => new()
    {
        Products = CrmSeedData.Products,
        Permissions = CrmSeedData.Permissions,
        RoleTemplates = CrmSeedData.RoleTemplates,
        RoleTemplatePermissions = CrmSeedData.RoleTemplatePermissions,
        OrganizationProducts = CrmSeedData.OrganizationProducts,
        Roles = CrmSeedData.Roles,
        RolePermissions = CrmSeedData.RolePermissions,
        Groups = CrmSeedData.Groups,
        GroupMemberships = CrmSeedData.GroupMemberships,
        Assignments = CrmSeedData.Assignments,
    };
}
