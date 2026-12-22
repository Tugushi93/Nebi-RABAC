using Nebi.AccessManagement.Core.Application.ProductIntegrations.Hr;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.PublicContracts;

namespace Nebi.AccessManagement.Infrastructure.Seed;

/// <summary>
/// The fixed development and testing access configuration.
/// </summary>
/// <remarks>
/// <para>
/// Every identifier is written out. Nothing is generated, randomised or derived from the clock,
/// so the same request produces the same decision on every run and on every machine. The expected
/// outcome of each seeded combination is documented in the README.
/// </para>
/// <para>
/// This is development and test data. It is not a production provisioning mechanism, and a
/// production deployment must start from a real store rather than from here.
/// </para>
/// </remarks>
public static class AccessConfigurationSeed
{
    /// <summary>The product that owns the administrative permission keys.</summary>
    public const string AccessProductId = AdministrativePermissions.AccessProductId;

    public static AccessConfigurationTables Create() => new()
    {
        Revision = 0,

        Organizations =
        [
            new Organization("org-a", "Nebi Georgia", EntityStatus.Active),
            new Organization("org-b", "Nebi Europe", EntityStatus.Active),
            new Organization("org-c", "Nebi Archive", EntityStatus.Disabled)
        ],

        Products =
        [
            new Product("hr", "Nebi HR", AuthorizationMode.ScopedRbac, EntityStatus.Active),
            new Product("crm", "Nebi CRM", AuthorizationMode.StandardRbac, EntityStatus.Active),

            // A second ordinary product, with no HR user in it. It is what makes product
            // isolation demonstrable rather than merely asserted.
            new Product("chat", "Nebi Chat", AuthorizationMode.StandardRbac, EntityStatus.Active),

            new Product("legacy", "Nebi Legacy Console", AuthorizationMode.StandardRbac, EntityStatus.Disabled),

            // Administrative rights are an ordinary product, so they are grantable, revocable and
            // auditable through the same mechanism as everything else.
            new Product(AccessProductId, "Nebi Access Control", AuthorizationMode.StandardRbac, EntityStatus.Active)
        ],

        Users =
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

            // HR scope demonstrators, one per Directory Group capability.
            new User("user-rusudan", "Rusudan Chkheidze", EntityStatus.Active),
            new User("user-vano", "Vano Gogoladze", EntityStatus.Active),
            new User("user-nodar", "Nodar Abuladze", EntityStatus.Active),
            new User("user-mindia", "Mindia Kapanadze", EntityStatus.Active)
        ],

        OrganizationMemberships =
        [
            new OrganizationMembership("user-nino", "org-a", EntityStatus.Active),
            new OrganizationMembership("user-giorgi", "org-a", EntityStatus.Active),
            new OrganizationMembership("user-giorgi", "org-b", EntityStatus.Active),
            new OrganizationMembership("user-mariam", "org-b", EntityStatus.Active),
            new OrganizationMembership("user-dato", "org-a", EntityStatus.Active),
            new OrganizationMembership("user-dato", "org-b", EntityStatus.Active),
            new OrganizationMembership("user-tamar", "org-a", EntityStatus.Active),
            new OrganizationMembership("user-zura", "org-a", EntityStatus.Active),
            new OrganizationMembership("user-ilia", "org-a", EntityStatus.Active),
            new OrganizationMembership("user-levan", "org-a", EntityStatus.Active),

            // A membership row that exists but is switched off. Selecting this organization is
            // refused exactly like having no row at all.
            new OrganizationMembership("user-levan", "org-b", EntityStatus.Disabled),

            new OrganizationMembership("user-ana", "org-a", EntityStatus.Active),
            new OrganizationMembership("user-keti", "org-a", EntityStatus.Active),
            new OrganizationMembership("user-vato", "org-b", EntityStatus.Active),
            new OrganizationMembership("user-bidzina", "org-a", EntityStatus.Active),

            new OrganizationMembership("user-rusudan", "org-a", EntityStatus.Active),
            new OrganizationMembership("user-vano", "org-a", EntityStatus.Active),
            new OrganizationMembership("user-nodar", "org-a", EntityStatus.Active),
            new OrganizationMembership("user-mindia", "org-a", EntityStatus.Active)
        ],

        Permissions =
        [
            new Permission("hr.profile.read", "hr", ScopeDimension.None, EntityStatus.Active),
            new Permission("hr.employee.list", "hr", ScopeDimension.None, EntityStatus.Active),
            new Permission("hr.employee.read", "hr", ScopeDimension.Person, EntityStatus.Active),
            new Permission("hr.employee.update", "hr", ScopeDimension.Person, EntityStatus.Active),
            new Permission("hr.vacation.approve", "hr", ScopeDimension.Person, EntityStatus.Active),
            new Permission("hr.report.read", "hr", ScopeDimension.Person, EntityStatus.Active),
            new Permission("hr.brand-report.read", "hr", ScopeDimension.Brand, EntityStatus.Active),

            // Retired in the catalog. Answered as unknown.
            new Permission("hr.employee.delete", "hr", ScopeDimension.Person, EntityStatus.Disabled),

            new Permission("crm.customer.list", "crm", ScopeDimension.None, EntityStatus.Active),
            new Permission("crm.customer.read", "crm", ScopeDimension.None, EntityStatus.Active),
            new Permission("crm.customer.create", "crm", ScopeDimension.None, EntityStatus.Active),
            new Permission("crm.customer.update", "crm", ScopeDimension.None, EntityStatus.Active),

            new Permission("chat.message.read", "chat", ScopeDimension.None, EntityStatus.Active),
            new Permission("chat.message.send", "chat", ScopeDimension.None, EntityStatus.Active),

            new Permission("legacy.report.read", "legacy", ScopeDimension.None, EntityStatus.Active),

            new Permission(AdministrativePermissions.DirectoryRead, AccessProductId, ScopeDimension.None, EntityStatus.Active),
            new Permission(AdministrativePermissions.GroupManage, AccessProductId, ScopeDimension.None, EntityStatus.Active),
            new Permission(AdministrativePermissions.RoleManage, AccessProductId, ScopeDimension.None, EntityStatus.Active),
            new Permission(AdministrativePermissions.PermissionManage, AccessProductId, ScopeDimension.None, EntityStatus.Active),
            new Permission(AdministrativePermissions.AssignmentManage, AccessProductId, ScopeDimension.None, EntityStatus.Active),
            new Permission(AdministrativePermissions.ScopeManage, AccessProductId, ScopeDimension.None, EntityStatus.Active),
            new Permission(AdministrativePermissions.AuditRead, AccessProductId, ScopeDimension.None, EntityStatus.Active)
        ],

        Roles =
        [
            new Role("role-hr-manager", "HR Manager", "hr"),
            new Role("role-hr-viewer", "HR Viewer", "hr"),
            new Role("role-hr-brand-reporting", "HR Brand Reporting", "hr"),
            new Role("role-crm-administrator", "CRM Administrator", "crm"),
            new Role("role-crm-operator", "CRM Operator", "crm"),
            new Role("role-chat-participant", "Chat Participant", "chat"),
            new Role("role-access-manager", "Access Manager", AccessProductId),
            new Role("role-access-auditor", "Access Auditor", AccessProductId)
        ],

        RolePermissions =
        [
            new RolePermission("role-hr-manager", "hr.profile.read"),
            new RolePermission("role-hr-manager", "hr.employee.list"),
            new RolePermission("role-hr-manager", "hr.employee.read"),
            new RolePermission("role-hr-manager", "hr.employee.update"),
            new RolePermission("role-hr-manager", "hr.vacation.approve"),
            new RolePermission("role-hr-manager", "hr.report.read"),

            new RolePermission("role-hr-viewer", "hr.profile.read"),
            new RolePermission("role-hr-viewer", "hr.employee.list"),
            new RolePermission("role-hr-viewer", "hr.employee.read"),

            new RolePermission("role-hr-brand-reporting", "hr.brand-report.read"),

            new RolePermission("role-crm-administrator", "crm.customer.list"),
            new RolePermission("role-crm-administrator", "crm.customer.read"),
            new RolePermission("role-crm-administrator", "crm.customer.create"),
            new RolePermission("role-crm-administrator", "crm.customer.update"),

            new RolePermission("role-crm-operator", "crm.customer.list"),
            new RolePermission("role-crm-operator", "crm.customer.read"),

            new RolePermission("role-chat-participant", "chat.message.read"),
            new RolePermission("role-chat-participant", "chat.message.send"),

            new RolePermission("role-access-manager", AdministrativePermissions.DirectoryRead),
            new RolePermission("role-access-manager", AdministrativePermissions.GroupManage),
            new RolePermission("role-access-manager", AdministrativePermissions.RoleManage),
            new RolePermission("role-access-manager", AdministrativePermissions.PermissionManage),
            new RolePermission("role-access-manager", AdministrativePermissions.AssignmentManage),
            new RolePermission("role-access-manager", AdministrativePermissions.ScopeManage),
            new RolePermission("role-access-manager", AdministrativePermissions.AuditRead),

            // Read without write: an auditor can see the configuration and its history, and
            // change neither.
            new RolePermission("role-access-auditor", AdministrativePermissions.DirectoryRead),
            new RolePermission("role-access-auditor", AdministrativePermissions.AuditRead)
        ],

        Groups =
        [
            new Group("grp-a-hr-managers", "HR Managers (A)", "hr", "org-a"),
            new Group("grp-a-hr-managers-unscoped", "HR Managers without scope (A)", "hr", "org-a"),
            new Group("grp-a-hr-viewers", "HR Viewers (A)", "hr", "org-a"),
            new Group("grp-a-hr-self-service", "HR Self Service (A)", "hr", "org-a"),
            new Group("grp-a-hr-dormant", "HR Managers dormant (A)", "hr", "org-a"),
            new Group("grp-b-hr-managers", "HR Managers (B)", "hr", "org-b"),
            new Group("grp-a-crm-admins", "CRM Administrators (A)", "crm", "org-a"),
            new Group("grp-a-crm-operators", "CRM Operators (A)", "crm", "org-a"),
            new Group("grp-b-crm-admins", "CRM Administrators (B)", "crm", "org-b"),
            new Group("grp-a-hr-eng-unit", "HR for Engineering only (A)", "hr", "org-a"),
            new Group("grp-a-hr-eng-tree", "HR for Engineering and below (A)", "hr", "org-a"),
            new Group("grp-a-hr-holder", "HR for my own units (A)", "hr", "org-a"),
            new Group("grp-a-hr-leadership", "HR for the leadership circle (A)", "hr", "org-a"),

            new Group("grp-a-chat-users", "Chat Users (A)", "chat", "org-a"),
            new Group("grp-a-access-managers", "Access Managers (A)", AccessProductId, "org-a"),
            new Group("grp-b-access-managers", "Access Managers (B)", AccessProductId, "org-b")
        ],

        UserGroups =
        [
            new UserGroup("user-nino", "grp-a-hr-managers"),
            new UserGroup("user-nino", "grp-a-crm-operators"),

            new UserGroup("user-giorgi", "grp-a-hr-viewers"),

            new UserGroup("user-mariam", "grp-b-hr-managers"),

            // Two groups in the same organization and product.
            new UserGroup("user-dato", "grp-a-crm-admins"),
            new UserGroup("user-dato", "grp-a-crm-operators"),
            new UserGroup("user-dato", "grp-b-crm-admins"),

            new UserGroup("user-tamar", "grp-a-hr-managers-unscoped"),

            // Zura holds the permission through one grant and a scope through another. The two
            // must not be combined; see the engine.
            new UserGroup("user-zura", "grp-a-hr-managers-unscoped"),
            new UserGroup("user-zura", "grp-a-hr-viewers"),

            new UserGroup("user-ilia", "grp-a-hr-self-service"),

            // Ana holds a complete, scoped HR Manager grant and is still refused, because she is
            // disabled.
            new UserGroup("user-ana", "grp-a-hr-dormant"),

            // Chat has its own population. No HR user is in it.
            new UserGroup("user-levan", "grp-a-chat-users"),

            new UserGroup("user-rusudan", "grp-a-hr-eng-unit"),
            new UserGroup("user-vano", "grp-a-hr-eng-tree"),
            new UserGroup("user-nodar", "grp-a-hr-holder"),
            new UserGroup("user-mindia", "grp-a-hr-leadership"),

            new UserGroup("user-keti", "grp-a-access-managers"),
            new UserGroup("user-vato", "grp-b-access-managers")
        ],

        GroupRoles =
        [
            new GroupRole("grant-a-hr-manager", "grp-a-hr-managers", "role-hr-manager"),

            // The same group also holds a second role: one group, several roles.
            new GroupRole("grant-a-hr-brand-reporting", "grp-a-hr-managers", "role-hr-brand-reporting"),

            new GroupRole("grant-a-hr-manager-unscoped", "grp-a-hr-managers-unscoped", "role-hr-manager"),
            new GroupRole("grant-a-hr-viewer", "grp-a-hr-viewers", "role-hr-viewer"),
            new GroupRole("grant-a-hr-self", "grp-a-hr-self-service", "role-hr-viewer"),
            new GroupRole("grant-a-hr-dormant", "grp-a-hr-dormant", "role-hr-manager"),

            new GroupRole("grant-b-hr-manager", "grp-b-hr-managers", "role-hr-manager"),
            new GroupRole("grant-b-hr-brand-reporting", "grp-b-hr-managers", "role-hr-brand-reporting"),

            new GroupRole("grant-a-crm-admin", "grp-a-crm-admins", "role-crm-administrator"),
            new GroupRole("grant-a-crm-operator", "grp-a-crm-operators", "role-crm-operator"),
            new GroupRole("grant-b-crm-admin", "grp-b-crm-admins", "role-crm-administrator"),

            new GroupRole("grant-a-hr-eng-unit", "grp-a-hr-eng-unit", "role-hr-manager"),
            new GroupRole("grant-a-hr-eng-tree", "grp-a-hr-eng-tree", "role-hr-manager"),
            new GroupRole("grant-a-hr-holder", "grp-a-hr-holder", "role-hr-manager"),
            new GroupRole("grant-a-hr-leadership", "grp-a-hr-leadership", "role-hr-manager"),

            new GroupRole("grant-a-chat", "grp-a-chat-users", "role-chat-participant"),

            new GroupRole("grant-a-access-manager", "grp-a-access-managers", "role-access-manager"),
            new GroupRole("grant-b-access-manager", "grp-b-access-managers", "role-access-manager")
        ],

        ScopeAssignments =
        [
            // HR Managers (A) reach the Finance department, and nothing else.
            new ScopeAssignment("scope-a-hr-manager-finance", "grant-a-hr-manager", ScopeKind.DirectoryGroup, "dg-a-finance"),

            // Brand reach, on the grant that carries the brand permission.
            new ScopeAssignment("scope-a-hr-brand-1", "grant-a-hr-brand-reporting", ScopeKind.Brand, "brand-a-1"),

            // HR Viewers (A) reach the IT department plus one named person: several rows add up.
            new ScopeAssignment("scope-a-hr-viewer-it", "grant-a-hr-viewer", ScopeKind.DirectoryGroup, "dg-a-it"),
            new ScopeAssignment("scope-a-hr-viewer-person", "grant-a-hr-viewer", ScopeKind.Person, "emp-a-finance-2"),

            // Self service reaches only the caller.
            new ScopeAssignment("scope-a-hr-self", "grant-a-hr-self", ScopeKind.Self, null),

            new ScopeAssignment("scope-a-hr-dormant-finance", "grant-a-hr-dormant", ScopeKind.DirectoryGroup, "dg-a-finance"),

            // One unit. Reaches Engineering's own people and stops there.
            new ScopeAssignment("scope-a-hr-eng-unit", "grant-a-hr-eng-unit", ScopeKind.DirectoryGroup, "dg-a-engineering"),

            // The same unit including everything beneath it. Identical mechanism, different
            // prepared group: the directory put Platform's people in this one.
            new ScopeAssignment("scope-a-hr-eng-tree", "grant-a-hr-eng-tree", ScopeKind.DirectoryGroup, "dg-a-engineering-tree"),

            // Reach that follows the holder instead of being written down.
            new ScopeAssignment("scope-a-hr-holder", "grant-a-hr-holder", ScopeKind.HolderGroup, HolderGroupSelectors.MyUnits),

            // A group that is not a unit at all.
            new ScopeAssignment("scope-a-hr-leadership", "grant-a-hr-leadership", ScopeKind.DirectoryGroup, "dg-a-leadership"),

            // HR Managers (B) reach everyone in their own organization, and every brand of it.
            new ScopeAssignment("scope-b-hr-manager-all", "grant-b-hr-manager", ScopeKind.EveryoneInOrganization, null),
            new ScopeAssignment("scope-b-hr-brand-all", "grant-b-hr-brand-reporting", ScopeKind.AllBrandsOfOrganization, null)

            // grant-a-hr-manager-unscoped deliberately has no rows: the permission is held, the
            // reach is nowhere.
        ],

        // HR reference data. Engineering has a child unit, Platform. That hierarchy exists only
        // here: authorization never reads a department and never learns that Platform sits under
        // Engineering. The directory is what knows, and it says so by publishing the groups below.
        Departments =
        [
            new Department("dept-a-finance", "org-a", "Finance"),
            new Department("dept-a-it", "org-a", "IT"),
            new Department("dept-a-engineering", "org-a", "Engineering"),
            new Department("dept-a-platform", "org-a", "Platform"),
            new Department("dept-b-finance", "org-b", "Finance")
        ],

        Employees =
        [
            new Employee("emp-a-finance-1", "org-a", "dept-a-finance", "Luka Beridze", null),
            new Employee("emp-a-finance-2", "org-a", "dept-a-finance", "Salome Kapanadze", null),
            new Employee("emp-a-it-1", "org-a", "dept-a-it", "Nika Jorjadze", null),
            new Employee("emp-a-it-self", "org-a", "dept-a-it", "Ilia Mikadze", "user-ilia"),

            new Employee("emp-a-eng-1", "org-a", "dept-a-engineering", "Giga Kvaratskhelia", null),
            new Employee("emp-a-eng-lead", "org-a", "dept-a-engineering", "Nodar Abuladze", "user-nodar"),
            new Employee("emp-a-platform-1", "org-a", "dept-a-platform", "Mariam Lomidze", null),

            new Employee("emp-b-finance-1", "org-b", "dept-b-finance", "Elene Tsiklauri", null)
        ],

        // The simulated directory. In a deployment these rows are pushed in by the group system;
        // here they are seeded. What matters is that they arrive already flattened.
        //
        // dg-a-engineering holds Engineering's own people. dg-a-engineering-tree holds Engineering
        // and Platform together, because the directory expanded the descendants before publishing.
        // A scope row naming the first reaches one unit; a scope row naming the second reaches the
        // subtree. The engine cannot tell them apart, which is exactly why it never has to walk a
        // hierarchy or agree with anyone about its shape.
        DirectoryGroups =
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
        ],

        DirectoryGroupMembers =
        [
            new DirectoryGroupMember("dg-a-finance", "emp-a-finance-1"),
            new DirectoryGroupMember("dg-a-finance", "emp-a-finance-2"),

            new DirectoryGroupMember("dg-a-it", "emp-a-it-1"),
            new DirectoryGroupMember("dg-a-it", "emp-a-it-self"),

            new DirectoryGroupMember("dg-a-engineering", "emp-a-eng-1"),
            new DirectoryGroupMember("dg-a-engineering", "emp-a-eng-lead"),

            new DirectoryGroupMember("dg-a-platform", "emp-a-platform-1"),

            // Pre-expanded by the directory: Engineering's own people plus Platform's.
            new DirectoryGroupMember("dg-a-engineering-tree", "emp-a-eng-1"),
            new DirectoryGroupMember("dg-a-engineering-tree", "emp-a-eng-lead"),
            new DirectoryGroupMember("dg-a-engineering-tree", "emp-a-platform-1"),

            new DirectoryGroupMember("dg-a-leadership", "emp-a-finance-1"),
            new DirectoryGroupMember("dg-a-leadership", "emp-a-it-1"),

            new DirectoryGroupMember("dg-b-finance", "emp-b-finance-1")
        ],

        Brands =
        [
            new Brand("brand-a-1", "org-a", "Upgaming GE"),
            new Brand("brand-a-2", "org-a", "Upgaming Mobile"),
            new Brand("brand-b-1", "org-b", "Upgaming EU")
        ]
    };

    /// <summary>The HR product identifier, kept in one place for the seed and its tests.</summary>
    public const string HrProductId = HrScopeIntegration.HrProductId;
}
