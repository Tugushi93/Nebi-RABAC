using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.PublicContracts;

namespace Nebi.AccessManagement.Platform.Infrastructure.Persistence;

/// <summary>
/// The part of the development seed that belongs to no product.
/// </summary>
/// <remarks>
/// <para>
/// Organizations, users, memberships and the platform tier are shared: every product sees the
/// same people in the same organizations, which is the whole reason Access Management is one
/// module rather than one per product.
/// </para>
/// <para>
/// The <c>access</c> product is here too. It carries the administrative permissions themselves
/// and has no module of its own, because administering access is not a business product: it is
/// how every other product is configured.
/// </para>
/// </remarks>
internal static class PlatformSeedData
{
    public const string AccessProductId = AdministrativePermissions.AccessProductId;

    public const string OrganizationAdministratorTemplate = AdministrativePermissions.OrganizationAdministratorTemplateId;

    public const string AccessAuditorTemplate = "tmpl-access-auditor";

    /// <summary>A disabled product with no module. It exists so disabled-product behaviour is testable.</summary>
    public const string LegacyProductId = "legacy";

    public static IReadOnlyList<Organization> Organizations =>
    [
        new Organization("org-a", "Nebi Georgia", EntityStatus.Active),
        new Organization("org-b", "Nebi Europe", EntityStatus.Active),
        new Organization("org-c", "Nebi Archive", EntityStatus.Disabled)
    ];

    public static IReadOnlyList<Product> Products =>
    [
        new Product(LegacyProductId, "Nebi Legacy Console", AuthorizationMode.StandardRbac, EntityStatus.Disabled),

        // Administrative rights are an ordinary product, so they are grantable, revocable and
        // auditable through the same mechanism as everything else.
        new Product(AccessProductId, "Nebi Access Control", AuthorizationMode.StandardRbac, EntityStatus.Active)
    ];

    public static IReadOnlyList<User> Users =>
    [
        new User("user-nino", "Nino Abashidze", EntityStatus.Active),
        new User("user-giorgi", "Giorgi Kiknadze", EntityStatus.Active),
        new User("user-mariam", "Mariam Gelashvili", EntityStatus.Active),
        new User("user-dato", "Dato Mchedlishvili", EntityStatus.Active),
        new User("user-tamar", "Tamar Kvaratskhelia", EntityStatus.Active),
        new User("user-zura", "Zura Lomidze", EntityStatus.Active),
        new User("user-ilia", "Ilia Mikadze", EntityStatus.Active),
        new User("user-levan", "Levan Topuria", EntityStatus.Active),
        new User("user-ana", "Ana Chikovani", EntityStatus.Disabled),

        // Access Managers.
        new User("user-keti", "Keti Nozadze", EntityStatus.Active),
        new User("user-vato", "Vato Beridze", EntityStatus.Active),

        // Holds no administrative permission at all, for the unauthorised-admin tests.
        new User("user-bidzina", "Bidzina Saluashvili", EntityStatus.Active),

        // HR scope demonstrators, one per Directory Group capability: a unit, a unit with its
        // descendants, and a group that is not a unit at all.
        new User("user-rusudan", "Rusudan Chkheidze", EntityStatus.Active),
        new User("user-vano", "Vano Gogoladze", EntityStatus.Active),
        new User("user-mindia", "Mindia Kapanadze", EntityStatus.Active),

        // In no group, and kept because emp-a-eng-lead is linked to him: an employee who is a
        // scope target and also has an account is a case worth having in the seed.
        new User("user-nodar", "Nodar Abuladze", EntityStatus.Active),

        // The platform administrator. Deliberately a member of NO organization: platform
        // authority is administrative and is not an organization membership, and this is the seed
        // that proves the two are separate.
        new User("user-platform", "Salome Platform-Operator", EntityStatus.Active)
    ];

    // The one tier above the organization. Explicit trusted configuration: a row, not a claim and
    // not a name match. It confers administrative authority over every organization and no
    // product permission anywhere, because the decision engine never reads this table, so
    // user-platform is refused crm.customer.list like any other stranger.
    public static IReadOnlyList<PlatformAdministrator> PlatformAdministrators =>
    [
        new PlatformAdministrator("user-platform", EntityStatus.Active)
    ];

    public static IReadOnlyList<OrganizationMembership> OrganizationMemberships =>
    [
        new OrganizationMembership("mem-nino-a", "user-nino", "org-a", EntityStatus.Active),
        new OrganizationMembership("mem-giorgi-a", "user-giorgi", "org-a", EntityStatus.Active),
        new OrganizationMembership("mem-giorgi-b", "user-giorgi", "org-b", EntityStatus.Active),
        new OrganizationMembership("mem-mariam-b", "user-mariam", "org-b", EntityStatus.Active),
        new OrganizationMembership("mem-dato-a", "user-dato", "org-a", EntityStatus.Active),
        new OrganizationMembership("mem-dato-b", "user-dato", "org-b", EntityStatus.Active),
        new OrganizationMembership("mem-tamar-a", "user-tamar", "org-a", EntityStatus.Active),
        new OrganizationMembership("mem-zura-a", "user-zura", "org-a", EntityStatus.Active),
        new OrganizationMembership("mem-ilia-a", "user-ilia", "org-a", EntityStatus.Active),
        new OrganizationMembership("mem-levan-a", "user-levan", "org-a", EntityStatus.Active),

        // A membership row that exists but is switched off. Selecting this organization is
        // refused exactly like having no row at all.
        new OrganizationMembership("mem-levan-b", "user-levan", "org-b", EntityStatus.Disabled),

        new OrganizationMembership("mem-ana-a", "user-ana", "org-a", EntityStatus.Active),
        new OrganizationMembership("mem-keti-a", "user-keti", "org-a", EntityStatus.Active),
        new OrganizationMembership("mem-vato-b", "user-vato", "org-b", EntityStatus.Active),
        new OrganizationMembership("mem-bidzina-a", "user-bidzina", "org-a", EntityStatus.Active),

        new OrganizationMembership("mem-rusudan-a", "user-rusudan", "org-a", EntityStatus.Active),
        new OrganizationMembership("mem-vano-a", "user-vano", "org-a", EntityStatus.Active),
        new OrganizationMembership("mem-nodar-a", "user-nodar", "org-a", EntityStatus.Active),
        new OrganizationMembership("mem-mindia-a", "user-mindia", "org-a", EntityStatus.Active)
    ];

    public static IReadOnlyList<Permission> Permissions =>
    [
        new Permission("legacy.report.read", LegacyProductId, ScopeDimension.None, EntityStatus.Active),

        new Permission(AdministrativePermissions.DirectoryRead, AccessProductId, ScopeDimension.None, EntityStatus.Active),
        new Permission(AdministrativePermissions.GroupManage, AccessProductId, ScopeDimension.None, EntityStatus.Active),
        new Permission(AdministrativePermissions.RoleManage, AccessProductId, ScopeDimension.None, EntityStatus.Active),
        new Permission(AdministrativePermissions.PermissionManage, AccessProductId, ScopeDimension.None, EntityStatus.Active),
        new Permission(AdministrativePermissions.AssignmentManage, AccessProductId, ScopeDimension.None, EntityStatus.Active),
        new Permission(AdministrativePermissions.ScopeManage, AccessProductId, ScopeDimension.None, EntityStatus.Active),
        new Permission(AdministrativePermissions.AuditRead, AccessProductId, ScopeDimension.None, EntityStatus.Active)
    ];

    public static IReadOnlyList<RoleTemplate> RoleTemplates =>
    [
        new RoleTemplate(OrganizationAdministratorTemplate, AccessProductId, "Organization Administrator"),
        new RoleTemplate(AccessAuditorTemplate, AccessProductId, "Access Auditor")
    ];

    public static IReadOnlyList<RoleTemplatePermission> RoleTemplatePermissions =>
    [
        new RoleTemplatePermission(OrganizationAdministratorTemplate, AdministrativePermissions.DirectoryRead),
        new RoleTemplatePermission(OrganizationAdministratorTemplate, AdministrativePermissions.GroupManage),
        new RoleTemplatePermission(OrganizationAdministratorTemplate, AdministrativePermissions.RoleManage),
        new RoleTemplatePermission(OrganizationAdministratorTemplate, AdministrativePermissions.PermissionManage),
        new RoleTemplatePermission(OrganizationAdministratorTemplate, AdministrativePermissions.AssignmentManage),
        new RoleTemplatePermission(OrganizationAdministratorTemplate, AdministrativePermissions.ScopeManage),
        new RoleTemplatePermission(OrganizationAdministratorTemplate, AdministrativePermissions.AuditRead),

        // Read without write: an auditor can see the configuration and its history, and change
        // neither.
        new RoleTemplatePermission(AccessAuditorTemplate, AdministrativePermissions.DirectoryRead),
        new RoleTemplatePermission(AccessAuditorTemplate, AdministrativePermissions.AuditRead)
    ];

    // The access product is enabled everywhere, including for the disabled org-c. It carries the
    // administrative permissions themselves, so making it a business subscription would make
    // administration depend on the very thing administration is used to configure.
    public static IReadOnlyList<OrganizationProduct> OrganizationProducts =>
    [
        new OrganizationProduct("org-a", AccessProductId, EntityStatus.Active),
        new OrganizationProduct("org-b", AccessProductId, EntityStatus.Active),
        new OrganizationProduct("org-c", AccessProductId, EntityStatus.Active)
    ];

    public static IReadOnlyList<Role> Roles =>
    [
        new Role("role-a-access-admin", "Organization Administrator", AccessProductId, "org-a", RoleType.Default, OrganizationAdministratorTemplate),
        new Role("role-a-access-auditor", "Access Auditor", AccessProductId, "org-a", RoleType.Default, AccessAuditorTemplate),

        new Role("role-b-access-admin", "Organization Administrator", AccessProductId, "org-b", RoleType.Default, OrganizationAdministratorTemplate),
        new Role("role-b-access-auditor", "Access Auditor", AccessProductId, "org-b", RoleType.Default, AccessAuditorTemplate)
    ];

    public static IReadOnlyList<RolePermission> RolePermissions =>
    [
        new RolePermission("role-a-access-admin", AdministrativePermissions.DirectoryRead),
        new RolePermission("role-a-access-admin", AdministrativePermissions.GroupManage),
        new RolePermission("role-a-access-admin", AdministrativePermissions.RoleManage),
        new RolePermission("role-a-access-admin", AdministrativePermissions.PermissionManage),
        new RolePermission("role-a-access-admin", AdministrativePermissions.AssignmentManage),
        new RolePermission("role-a-access-admin", AdministrativePermissions.ScopeManage),
        new RolePermission("role-a-access-admin", AdministrativePermissions.AuditRead),

        new RolePermission("role-a-access-auditor", AdministrativePermissions.DirectoryRead),
        new RolePermission("role-a-access-auditor", AdministrativePermissions.AuditRead),

        new RolePermission("role-b-access-admin", AdministrativePermissions.DirectoryRead),
        new RolePermission("role-b-access-admin", AdministrativePermissions.GroupManage),
        new RolePermission("role-b-access-admin", AdministrativePermissions.RoleManage),
        new RolePermission("role-b-access-admin", AdministrativePermissions.PermissionManage),
        new RolePermission("role-b-access-admin", AdministrativePermissions.AssignmentManage),
        new RolePermission("role-b-access-admin", AdministrativePermissions.ScopeManage),
        new RolePermission("role-b-access-admin", AdministrativePermissions.AuditRead),

        new RolePermission("role-b-access-auditor", AdministrativePermissions.DirectoryRead),
        new RolePermission("role-b-access-auditor", AdministrativePermissions.AuditRead)
    ];

    public static IReadOnlyList<Group> Groups =>
    [
        new Group("grp-a-access-managers", "Access Managers (A)", AccessProductId, "org-a"),
        new Group("grp-b-access-managers", "Access Managers (B)", AccessProductId, "org-b")
    ];

    public static IReadOnlyList<GroupMembership> GroupMemberships =>
    [
        new GroupMembership("mem-keti-a", "grp-a-access-managers"),
        new GroupMembership("mem-vato-b", "grp-b-access-managers")
    ];

    public static IReadOnlyList<Assignment> Assignments =>
    [
        new Assignment("assignment-a-access-manager", "org-a", "grp-a-access-managers", "role-a-access-admin"),
        new Assignment("assignment-b-access-manager", "org-b", "grp-b-access-managers", "role-b-access-admin")
    ];

    // ---- brands ---------------------------------------------------------------------------------
    //
    // A brand belongs to an organization and is owned by the platform tier: created, renamed and
    // switched on or off here. Which products a brand is available in is a separate per-product
    // fact, contributed by each product's own seed as OrganizationProductBrand rows, so this
    // table names no product.
    public static IReadOnlyList<Brand> Brands =>
    [
        new Brand("brand-a-1", "org-a", "Upgaming GE", EntityStatus.Active),
        new Brand("brand-a-2", "org-a", "Upgaming Mobile", EntityStatus.Active),
        new Brand("brand-b-1", "org-b", "Upgaming EU", EntityStatus.Active)
    ];

    /// <summary>The platform rows as one partial table set, for the composer to concatenate.</summary>
    public static AccessConfigurationTables Tables => new()
    {
        Organizations = Organizations,
        Products = Products,
        Users = Users,
        PlatformAdministrators = PlatformAdministrators,
        OrganizationMemberships = OrganizationMemberships,
        Permissions = Permissions,
        RoleTemplates = RoleTemplates,
        RoleTemplatePermissions = RoleTemplatePermissions,
        OrganizationProducts = OrganizationProducts,
        Roles = Roles,
        RolePermissions = RolePermissions,
        Groups = Groups,
        GroupMemberships = GroupMemberships,
        Assignments = Assignments,
        Brands = Brands
    };
}
