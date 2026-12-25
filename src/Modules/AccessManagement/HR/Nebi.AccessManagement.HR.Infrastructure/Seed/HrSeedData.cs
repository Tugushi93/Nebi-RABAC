using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.HR.Core.Domain;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.HR.Core.Domain.Catalog;
using static Nebi.AccessManagement.HR.Core.Domain.Catalog.HrPermissionCatalog;

namespace Nebi.AccessManagement.HR.Infrastructure.Seed;

/// <summary>
/// Everything in the development seed that belongs to HR.
/// </summary>
/// <remarks>
/// <para>
/// Owned by HR, in HR's own Infrastructure. The composition root hands these rows to the
/// platform, which concatenates whatever modules the deployment registered. A deployment without
/// HR has no HR rows because nothing contributed them.
/// </para>
/// <para>
/// The permission keys and template identifiers are the HR module own constants, not copies of
/// them. A key renamed in <c>HrPermissionCatalog</c> stops compiling here rather than silently
/// seeding a row no HR endpoint checks.
/// </para>
/// <para>
/// This is development and test data. It is not a production provisioning mechanism.
/// </para>
/// </remarks>
public static class HrSeedData
{
    public const string ProductId = HrProduct.Id;

    public static IReadOnlyList<Product> Products =>
    [
        new Product(ProductId, "Nebi HR", AuthorizationMode.ScopedRbac, EntityStatus.Active)
    ];

    public static IReadOnlyList<Permission> Permissions =>
    [
        new Permission(ProfileRead, ProductId, ScopeDimension.None, EntityStatus.Active),
        new Permission(EmployeeList, ProductId, ScopeDimension.Person, EntityStatus.Active),
        new Permission(EmployeeRead, ProductId, ScopeDimension.Person, EntityStatus.Active),
        new Permission(EmployeeUpdate, ProductId, ScopeDimension.Person, EntityStatus.Active),
        new Permission(VacationApprove, ProductId, ScopeDimension.Person, EntityStatus.Active),
        new Permission(ReportRead, ProductId, ScopeDimension.Person, EntityStatus.Active),
        new Permission(BrandReportRead, ProductId, ScopeDimension.Brand, EntityStatus.Active),

        // Retired in the catalog. Answered as unknown.
        new Permission(EmployeeDelete, ProductId, ScopeDimension.Person, EntityStatus.Disabled)
    ];

    public static IReadOnlyList<RoleTemplate> RoleTemplates =>
    [
        new RoleTemplate(HrDefaultRoleTemplates.Manager, ProductId, "HR Manager"),
        new RoleTemplate(HrDefaultRoleTemplates.Viewer, ProductId, "HR Viewer"),
        new RoleTemplate(HrDefaultRoleTemplates.BrandReporting, ProductId, "HR Brand Reporting")
    ];

    public static IReadOnlyList<RoleTemplatePermission> RoleTemplatePermissions =>
    [
        new RoleTemplatePermission(HrDefaultRoleTemplates.Manager, ProfileRead),
        new RoleTemplatePermission(HrDefaultRoleTemplates.Manager, EmployeeList),
        new RoleTemplatePermission(HrDefaultRoleTemplates.Manager, EmployeeRead),
        new RoleTemplatePermission(HrDefaultRoleTemplates.Manager, EmployeeUpdate),
        new RoleTemplatePermission(HrDefaultRoleTemplates.Manager, VacationApprove),
        new RoleTemplatePermission(HrDefaultRoleTemplates.Manager, ReportRead),

        new RoleTemplatePermission(HrDefaultRoleTemplates.Viewer, ProfileRead),
        new RoleTemplatePermission(HrDefaultRoleTemplates.Viewer, EmployeeList),
        new RoleTemplatePermission(HrDefaultRoleTemplates.Viewer, EmployeeRead),

        new RoleTemplatePermission(HrDefaultRoleTemplates.BrandReporting, BrandReportRead)
    ];

    public static IReadOnlyList<OrganizationProduct> OrganizationProducts =>
    [
        new OrganizationProduct("org-a", ProductId, EntityStatus.Active),
        new OrganizationProduct("org-b", ProductId, EntityStatus.Active)
    ];

    public static IReadOnlyList<Role> Roles =>
    [
        new Role("role-a-hr-manager", "HR Manager", ProductId, "org-a", RoleType.Default, HrDefaultRoleTemplates.Manager),
        new Role("role-a-hr-viewer", "HR Viewer", ProductId, "org-a", RoleType.Default, HrDefaultRoleTemplates.Viewer),
        new Role("role-a-hr-brand-reporting", "HR Brand Reporting", ProductId, "org-a", RoleType.Default, HrDefaultRoleTemplates.BrandReporting),

        new Role("role-b-hr-manager", "HR Manager", ProductId, "org-b", RoleType.Default, HrDefaultRoleTemplates.Manager),
        new Role("role-b-hr-viewer", "HR Viewer", ProductId, "org-b", RoleType.Default, HrDefaultRoleTemplates.Viewer),
        new Role("role-b-hr-brand-reporting", "HR Brand Reporting", ProductId, "org-b", RoleType.Default, HrDefaultRoleTemplates.BrandReporting)
    ];

    public static IReadOnlyList<RolePermission> RolePermissions =>
    [
        new RolePermission("role-a-hr-manager", ProfileRead),
        new RolePermission("role-a-hr-manager", EmployeeList),
        new RolePermission("role-a-hr-manager", EmployeeRead),
        new RolePermission("role-a-hr-manager", EmployeeUpdate),
        new RolePermission("role-a-hr-manager", VacationApprove),
        new RolePermission("role-a-hr-manager", ReportRead),

        new RolePermission("role-a-hr-viewer", ProfileRead),
        new RolePermission("role-a-hr-viewer", EmployeeList),
        new RolePermission("role-a-hr-viewer", EmployeeRead),

        new RolePermission("role-a-hr-brand-reporting", BrandReportRead),

        new RolePermission("role-b-hr-manager", ProfileRead),
        new RolePermission("role-b-hr-manager", EmployeeList),
        new RolePermission("role-b-hr-manager", EmployeeRead),
        new RolePermission("role-b-hr-manager", EmployeeUpdate),
        new RolePermission("role-b-hr-manager", VacationApprove),
        new RolePermission("role-b-hr-manager", ReportRead),

        new RolePermission("role-b-hr-viewer", ProfileRead),
        new RolePermission("role-b-hr-viewer", EmployeeList),
        new RolePermission("role-b-hr-viewer", EmployeeRead),

        new RolePermission("role-b-hr-brand-reporting", BrandReportRead)
    ];

    public static IReadOnlyList<Group> Groups =>
    [
        new Group("grp-a-hr-managers", "HR Managers (A)", ProductId, "org-a"),
        new Group("grp-a-hr-managers-unscoped", "HR Managers without scope (A)", ProductId, "org-a"),
        new Group("grp-a-hr-viewers", "HR Viewers (A)", ProductId, "org-a"),
        new Group("grp-a-hr-self-service", "HR Self Service (A)", ProductId, "org-a"),
        new Group("grp-a-hr-dormant", "HR Managers dormant (A)", ProductId, "org-a"),
        new Group("grp-b-hr-managers", "HR Managers (B)", ProductId, "org-b"),
        new Group("grp-a-hr-eng-unit", "HR for Engineering only (A)", ProductId, "org-a"),
        new Group("grp-a-hr-eng-tree", "HR for Engineering and below (A)", ProductId, "org-a"),
        new Group("grp-a-hr-leadership", "HR for the leadership circle (A)", ProductId, "org-a")
    ];

    public static IReadOnlyList<GroupMembership> GroupMemberships =>
    [
        new GroupMembership("mem-nino-a", "grp-a-hr-managers"),
        new GroupMembership("mem-giorgi-a", "grp-a-hr-viewers"),
        new GroupMembership("mem-mariam-b", "grp-b-hr-managers"),
        new GroupMembership("mem-tamar-a", "grp-a-hr-managers-unscoped"),

        // Zura holds the permission through one assignment and a scope through another. The two
        // must not be combined; see the engine.
        new GroupMembership("mem-zura-a", "grp-a-hr-managers-unscoped"),
        new GroupMembership("mem-zura-a", "grp-a-hr-viewers"),

        new GroupMembership("mem-ilia-a", "grp-a-hr-self-service"),

        // Ana holds a complete, scoped HR Manager assignment and is still refused, because she is
        // disabled.
        new GroupMembership("mem-ana-a", "grp-a-hr-dormant"),

        new GroupMembership("mem-rusudan-a", "grp-a-hr-eng-unit"),
        new GroupMembership("mem-vano-a", "grp-a-hr-eng-tree"),
        new GroupMembership("mem-mindia-a", "grp-a-hr-leadership")
    ];

    public static IReadOnlyList<Assignment> Assignments =>
    [
        new Assignment("assignment-a-hr-manager", "org-a", "grp-a-hr-managers", "role-a-hr-manager"),

        // The same group also holds a second role: one group, several roles.
        new Assignment("assignment-a-hr-brand-reporting", "org-a", "grp-a-hr-managers", "role-a-hr-brand-reporting"),

        new Assignment("assignment-a-hr-manager-unscoped", "org-a", "grp-a-hr-managers-unscoped", "role-a-hr-manager"),
        new Assignment("assignment-a-hr-viewer", "org-a", "grp-a-hr-viewers", "role-a-hr-viewer"),
        new Assignment("assignment-a-hr-self", "org-a", "grp-a-hr-self-service", "role-a-hr-viewer"),
        new Assignment("assignment-a-hr-dormant", "org-a", "grp-a-hr-dormant", "role-a-hr-manager"),

        new Assignment("assignment-b-hr-manager", "org-b", "grp-b-hr-managers", "role-b-hr-manager"),
        new Assignment("assignment-b-hr-brand-reporting", "org-b", "grp-b-hr-managers", "role-b-hr-brand-reporting"),

        new Assignment("assignment-a-hr-eng-unit", "org-a", "grp-a-hr-eng-unit", "role-a-hr-manager"),
        new Assignment("assignment-a-hr-eng-tree", "org-a", "grp-a-hr-eng-tree", "role-a-hr-manager"),
        new Assignment("assignment-a-hr-leadership", "org-a", "grp-a-hr-leadership", "role-a-hr-manager")
    ];

    public static IReadOnlyList<AssignmentScope> AssignmentScopes =>
    [
        // HR Managers (A) reach the Finance department, and nothing else.
        new AssignmentScope("scope-a-hr-manager-finance", "assignment-a-hr-manager", ScopeKind.DirectoryGroup, "dg-a-finance"),

        // Brand reach, on the assignment that carries the brand permission.
        new AssignmentScope("scope-a-hr-brand-1", "assignment-a-hr-brand-reporting", ScopeKind.Brand, "brand-a-1"),

        // HR Viewers (A) reach the IT department plus one named person: several rows add up.
        new AssignmentScope("scope-a-hr-viewer-it", "assignment-a-hr-viewer", ScopeKind.DirectoryGroup, "dg-a-it"),
        new AssignmentScope("scope-a-hr-viewer-person", "assignment-a-hr-viewer", ScopeKind.Person, "emp-a-finance-2"),

        // Self service reaches only the caller.
        new AssignmentScope("scope-a-hr-self", "assignment-a-hr-self", ScopeKind.Self, null),

        new AssignmentScope("scope-a-hr-dormant-finance", "assignment-a-hr-dormant", ScopeKind.DirectoryGroup, "dg-a-finance"),

        // One unit. Reaches Engineering own people and stops there.
        new AssignmentScope("scope-a-hr-eng-unit", "assignment-a-hr-eng-unit", ScopeKind.DirectoryGroup, "dg-a-engineering"),

        // The same unit including everything beneath it. Identical mechanism, different prepared
        // group: the directory put Platform people in this one.
        new AssignmentScope("scope-a-hr-eng-tree", "assignment-a-hr-eng-tree", ScopeKind.DirectoryGroup, "dg-a-engineering-tree"),

        // A group that is not a unit at all.
        new AssignmentScope("scope-a-hr-leadership", "assignment-a-hr-leadership", ScopeKind.DirectoryGroup, "dg-a-leadership"),

        // HR Managers (B) reach everyone in their own organization, and every brand of it.
        new AssignmentScope("scope-b-hr-manager-all", "assignment-b-hr-manager", ScopeKind.EveryoneInOrganization, null),
        new AssignmentScope("scope-b-hr-brand-all", "assignment-b-hr-brand-reporting", ScopeKind.AllBrandsOfOrganization, null)

        // assignment-a-hr-manager-unscoped deliberately has no rows: the permission is held, the
        // reach is nowhere.
    ];

    // ---- HR reference data ---------------------------------------------------------------------
    //
    // These tables live in the shared kernel because the Authorization engine resolves scope
    // against them, and the engine may not be changed. The rows are HR own, so they are written
    // here: the data belongs to HR even though the schema currently does not.
    //
    // Engineering has a child unit, Platform. That hierarchy exists only in Departments:
    // authorization never reads a department and never learns that Platform sits under
    // Engineering. The directory is what knows, and it says so by publishing the groups below.

    public static IReadOnlyList<Department> Departments =>
    [
        new Department("dept-a-finance", "org-a", "Finance"),
        new Department("dept-a-it", "org-a", "IT"),
        new Department("dept-a-engineering", "org-a", "Engineering"),
        new Department("dept-a-platform", "org-a", "Platform"),
        new Department("dept-b-finance", "org-b", "Finance")
    ];

    public static IReadOnlyList<Employee> Employees =>
    [
        new Employee("emp-a-finance-1", "org-a", "dept-a-finance", "Luka Beridze", null),
        new Employee("emp-a-finance-2", "org-a", "dept-a-finance", "Salome Kapanadze", null),
        new Employee("emp-a-it-1", "org-a", "dept-a-it", "Nika Jorjadze", null),
        new Employee("emp-a-it-self", "org-a", "dept-a-it", "Ilia Mikadze", "user-ilia"),

        new Employee("emp-a-eng-1", "org-a", "dept-a-engineering", "Giga Kvaratskhelia", null),
        new Employee("emp-a-eng-lead", "org-a", "dept-a-engineering", "Nodar Abuladze", "user-nodar"),
        new Employee("emp-a-platform-1", "org-a", "dept-a-platform", "Mariam Lomidze", null),

        new Employee("emp-b-finance-1", "org-b", "dept-b-finance", "Elene Tsiklauri", null)
    ];

    // The simulated directory. In a deployment these rows are pushed in by the group system; here
    // they are seeded. What matters is that they arrive already flattened.
    //
    // dg-a-engineering holds Engineering own people. dg-a-engineering-tree holds Engineering and
    // Platform together, because the directory expanded the descendants before publishing. A
    // scope row naming the first reaches one unit; a scope row naming the second reaches the
    // subtree. The engine cannot tell them apart, which is exactly why it never has to walk a
    // hierarchy or agree with anyone about its shape.
    public static IReadOnlyList<DirectoryGroup> DirectoryGroups =>
    [
        new DirectoryGroup("dg-a-finance", "org-a", "Finance", DirectoryGroupKind.OrganizationalUnit),
        new DirectoryGroup("dg-a-it", "org-a", "IT", DirectoryGroupKind.OrganizationalUnit),
        new DirectoryGroup("dg-a-engineering", "org-a", "Engineering", DirectoryGroupKind.OrganizationalUnit),
        new DirectoryGroup("dg-a-platform", "org-a", "Platform", DirectoryGroupKind.OrganizationalUnit),

        new DirectoryGroup(
            "dg-a-engineering-tree",
            "org-a",
            "Engineering and below",
            DirectoryGroupKind.OrganizationalUnitWithDescendants),

        // Not a unit: a standing group that cuts across the org chart.
        new DirectoryGroup("dg-a-leadership", "org-a", "Leadership circle", DirectoryGroupKind.Group),

        new DirectoryGroup("dg-b-finance", "org-b", "Finance", DirectoryGroupKind.OrganizationalUnit)
    ];

    public static IReadOnlyList<DirectoryGroupMember> DirectoryGroupMembers =>
    [
        new DirectoryGroupMember("dg-a-finance", "emp-a-finance-1"),
        new DirectoryGroupMember("dg-a-finance", "emp-a-finance-2"),

        new DirectoryGroupMember("dg-a-it", "emp-a-it-1"),
        new DirectoryGroupMember("dg-a-it", "emp-a-it-self"),

        new DirectoryGroupMember("dg-a-engineering", "emp-a-eng-1"),
        new DirectoryGroupMember("dg-a-engineering", "emp-a-eng-lead"),

        new DirectoryGroupMember("dg-a-platform", "emp-a-platform-1"),

        // Pre-expanded by the directory: Engineering own people plus Platform.
        new DirectoryGroupMember("dg-a-engineering-tree", "emp-a-eng-1"),
        new DirectoryGroupMember("dg-a-engineering-tree", "emp-a-eng-lead"),
        new DirectoryGroupMember("dg-a-engineering-tree", "emp-a-platform-1"),

        new DirectoryGroupMember("dg-a-leadership", "emp-a-finance-1"),
        new DirectoryGroupMember("dg-a-leadership", "emp-a-it-1"),

        new DirectoryGroupMember("dg-b-finance", "emp-b-finance-1")
    ];

    // The brands themselves are platform rows. HR declares in which organizations its Brand
    // dimension may reach them: an availability row per brand and organization.
    public static IReadOnlyList<OrganizationProductBrand> OrganizationProductBrands =>
    [
        new OrganizationProductBrand("org-a", ProductId, "brand-a-1", EntityStatus.Active),
        new OrganizationProductBrand("org-a", ProductId, "brand-a-2", EntityStatus.Active),
        new OrganizationProductBrand("org-b", ProductId, "brand-b-1", EntityStatus.Active)
    ];

    /// <summary>The HR rows as one partial table set, for the composition root to hand to the platform.</summary>
    public static AccessConfigurationTables Tables => new()
    {
        Products = HrSeedData.Products,
        Permissions = HrSeedData.Permissions,
        RoleTemplates = HrSeedData.RoleTemplates,
        RoleTemplatePermissions = HrSeedData.RoleTemplatePermissions,
        OrganizationProducts = HrSeedData.OrganizationProducts,
        Roles = HrSeedData.Roles,
        RolePermissions = HrSeedData.RolePermissions,
        Groups = HrSeedData.Groups,
        GroupMemberships = HrSeedData.GroupMemberships,
        Assignments = HrSeedData.Assignments,
            AssignmentScopes = HrSeedData.AssignmentScopes,
            Departments = HrSeedData.Departments,
            Employees = HrSeedData.Employees,
            DirectoryGroups = HrSeedData.DirectoryGroups,
            DirectoryGroupMembers = HrSeedData.DirectoryGroupMembers,
            OrganizationProductBrands = HrSeedData.OrganizationProductBrands,
    };
}
