using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Tikito.Core.Domain;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.Tikito.Core.Domain.Catalog;
using static Nebi.AccessManagement.Tikito.Core.Domain.Catalog.TikitoPermissionCatalog;

namespace Nebi.AccessManagement.Tikito.Infrastructure.Seed;

/// <summary>
/// The rows Tikito contributes to the development seed.
/// </summary>
/// <remarks>
/// <para>
/// Tikito names no user, organization or brand of its own: those are platform rows. What it
/// contributes is its product, its catalogue, which organizations have it, the Default roles
/// those organizations were provisioned with, one configured group per organization, and — as
/// <see cref="OrganizationProductBrand"/> rows — which of the platform's brands Tikito may reach
/// in each organization.
/// </para>
/// <para>
/// The seeded reach is deliberately narrow. Giorgi operates Tikito in org-a and reaches brand-a-1
/// only; brand-a-2 is available to Tikito but assigned to nobody, which is the state every
/// "explicit brand access does not expand" scenario starts from. Mariam manages Tikito in org-b
/// through an explicit AllBrandsOfOrganization row.
/// </para>
/// </remarks>
public static class TikitoSeedData
{
    public const string ProductId = TikitoProduct.Id;

    public static IReadOnlyList<Product> Products =>
    [
        new Product(ProductId, "Tikito", AuthorizationMode.ScopedRbac, EntityStatus.Active)
    ];

    public static IReadOnlyList<Permission> Permissions =>
    [
        .. TikitoPermissionCatalog.All.Select(definition =>
            new Permission(definition.PermissionKey, ProductId, definition.TargetDimension, definition.Status))
    ];

    public static IReadOnlyList<RoleTemplate> RoleTemplates =>
    [
        .. TikitoDefaultRoleTemplates.All.Select(template =>
            new RoleTemplate(template.TemplateRoleId, ProductId, template.Name))
    ];

    public static IReadOnlyList<RoleTemplatePermission> RoleTemplatePermissions =>
    [
        .. TikitoDefaultRoleTemplates.All.SelectMany(template =>
            template.PermissionKeys.Select(key => new RoleTemplatePermission(template.TemplateRoleId, key)))
    ];

    public static IReadOnlyList<OrganizationProduct> OrganizationProducts =>
    [
        new OrganizationProduct("org-a", ProductId, EntityStatus.Active),
        new OrganizationProduct("org-b", ProductId, EntityStatus.Active)
    ];

    // Which of the platform's brands Tikito may reach, per organization. Brand existence and
    // status are the platform's; this is availability inside Tikito and nothing more.
    public static IReadOnlyList<OrganizationProductBrand> OrganizationProductBrands =>
    [
        new OrganizationProductBrand("org-a", ProductId, "brand-a-1", EntityStatus.Active),
        new OrganizationProductBrand("org-a", ProductId, "brand-a-2", EntityStatus.Active),
        new OrganizationProductBrand("org-b", ProductId, "brand-b-1", EntityStatus.Active)
    ];

    // One Default role per template per organization, exactly as enabling the product would
    // provision them. Each is the organization's own copy; changing one changes no other.
    public static IReadOnlyList<Role> Roles =>
    [
        new Role("role-a-tikito-viewer", "Tikito Viewer", ProductId, "org-a", RoleType.Default, TikitoDefaultRoleTemplates.Viewer),
        new Role("role-a-tikito-operator", "Tikito Operator", ProductId, "org-a", RoleType.Default, TikitoDefaultRoleTemplates.Operator),
        new Role("role-a-tikito-manager", "Tikito Manager", ProductId, "org-a", RoleType.Default, TikitoDefaultRoleTemplates.Manager),
        new Role("role-a-tikito-administrator", "Tikito Administrator", ProductId, "org-a", RoleType.Default, TikitoDefaultRoleTemplates.Administrator),

        new Role("role-b-tikito-viewer", "Tikito Viewer", ProductId, "org-b", RoleType.Default, TikitoDefaultRoleTemplates.Viewer),
        new Role("role-b-tikito-operator", "Tikito Operator", ProductId, "org-b", RoleType.Default, TikitoDefaultRoleTemplates.Operator),
        new Role("role-b-tikito-manager", "Tikito Manager", ProductId, "org-b", RoleType.Default, TikitoDefaultRoleTemplates.Manager),
        new Role("role-b-tikito-administrator", "Tikito Administrator", ProductId, "org-b", RoleType.Default, TikitoDefaultRoleTemplates.Administrator)
    ];

    public static IReadOnlyList<RolePermission> RolePermissions =>
    [
        .. Roles.SelectMany(role =>
            TikitoDefaultRoleTemplates.All
                .Single(template => template.TemplateRoleId == role.TemplateRoleId)
                .PermissionKeys
                .Select(key => new RolePermission(role.RoleId, key)))
    ];

    public static IReadOnlyList<Group> Groups =>
    [
        new Group("grp-a-tikito-operators", "Tikito Operators (A)", ProductId, "org-a"),
        new Group("grp-a-tikito-viewers", "Tikito Viewers (A)", ProductId, "org-a"),
        new Group("grp-b-tikito-managers", "Tikito Managers (B)", ProductId, "org-b")
    ];

    public static IReadOnlyList<GroupMembership> GroupMemberships =>
    [
        new GroupMembership("mem-giorgi-a", "grp-a-tikito-operators"),
        new GroupMembership("mem-nino-a", "grp-a-tikito-viewers"),
        new GroupMembership("mem-mariam-b", "grp-b-tikito-managers")
    ];

    public static IReadOnlyList<Assignment> Assignments =>
    [
        new Assignment("assignment-a-tikito-operator", "org-a", "grp-a-tikito-operators", "role-a-tikito-operator"),
        new Assignment("assignment-a-tikito-viewer", "org-a", "grp-a-tikito-viewers", "role-a-tikito-viewer"),
        new Assignment("assignment-b-tikito-manager", "org-b", "grp-b-tikito-managers", "role-b-tikito-manager")
    ];

    public static IReadOnlyList<AssignmentScope> AssignmentScopes =>
    [
        // Giorgi reaches brand-a-1 and nothing else: brand-a-2 is available to Tikito in org-a
        // and assigned to nobody.
        new AssignmentScope("scope-a-tikito-operator-brand-1", "assignment-a-tikito-operator", ScopeKind.Brand, "brand-a-1"),

        // Nino views tickets of every brand org-a has in Tikito.
        new AssignmentScope("scope-a-tikito-viewer-all", "assignment-a-tikito-viewer", ScopeKind.AllBrandsOfOrganization, null),

        // Mariam reaches every brand org-b has in Tikito, as an explicit wildcard.
        new AssignmentScope("scope-b-tikito-manager-all", "assignment-b-tikito-manager", ScopeKind.AllBrandsOfOrganization, null)
    ];

    /// <summary>The Tikito rows as one partial table set, for the composition root to hand to the platform.</summary>
    public static AccessConfigurationTables Tables => new()
    {
        Products = Products,
        Permissions = Permissions,
        RoleTemplates = RoleTemplates,
        RoleTemplatePermissions = RoleTemplatePermissions,
        OrganizationProducts = OrganizationProducts,
        OrganizationProductBrands = OrganizationProductBrands,
        Roles = Roles,
        RolePermissions = RolePermissions,
        Groups = Groups,
        GroupMemberships = GroupMemberships,
        Assignments = Assignments,
        AssignmentScopes = AssignmentScopes
    };
}
