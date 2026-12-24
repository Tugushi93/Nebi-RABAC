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

    // ---- Default Role template identifiers ---------------------------------------------------
    //
    // Stable, because provisioning uses them to recognise a Default role an organization already
    // has. Renaming one would make the next product activation create a duplicate instead of
    // finding the existing instance.

    public const string HrManagerTemplate = "tmpl-hr-manager";
    public const string HrViewerTemplate = "tmpl-hr-viewer";
    public const string HrBrandReportingTemplate = "tmpl-hr-brand-reporting";
    public const string CrmAdministratorTemplate = "tmpl-crm-administrator";
    public const string CrmOperatorTemplate = "tmpl-crm-operator";
    public const string ChatParticipantTemplate = "tmpl-chat-participant";

    /// <summary>The Default role that makes someone an Organization Administrator.</summary>
    public const string OrganizationAdministratorTemplate = AdministrativePermissions.OrganizationAdministratorTemplateId;

    public const string AccessAuditorTemplate = "tmpl-access-auditor";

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

            // HR scope demonstrators, one per Directory Group capability: a unit, a unit with
            // its descendants, and a group that is not a unit at all.
            new User("user-rusudan", "Rusudan Chkheidze", EntityStatus.Active),
            new User("user-vano", "Vano Gogoladze", EntityStatus.Active),
            new User("user-mindia", "Mindia Kapanadze", EntityStatus.Active),

            // In no group, and kept because emp-a-eng-lead is linked to him: an employee who is
            // a scope target and also has an account is a case worth having in the seed.
            new User("user-nodar", "Nodar Abuladze", EntityStatus.Active),

            // The platform administrator. Deliberately a member of NO organization: platform
            // authority is administrative and is not an organization membership, and this is the
            // seed that proves the two are separate.
            new User("user-platform", "Salome Platform-Operator", EntityStatus.Active)
        ],

        // The one tier above the organization. Explicit trusted configuration — a row, not a
        // claim and not a name match. It confers administrative authority over every
        // organization and no product permission anywhere: the decision engine never reads this
        // table, so user-platform is refused crm.customer.list like any other stranger.
        PlatformAdministrators =
        [
            new PlatformAdministrator("user-platform", EntityStatus.Active)
        ],

        OrganizationMemberships =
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

        // ---- the global Default Role catalogue ------------------------------------------------
        //
        // Templates are configuration, not authorization roles. No group may reference one and
        // the engine never reads one; they exist to be copied into per-organization roles when a
        // product is enabled. Editing a template changes what the NEXT organization gets and
        // leaves every existing one exactly as its administrator left it.
        RoleTemplates =
        [
            new RoleTemplate(HrManagerTemplate, "hr", "HR Manager"),
            new RoleTemplate(HrViewerTemplate, "hr", "HR Viewer"),
            new RoleTemplate(HrBrandReportingTemplate, "hr", "HR Brand Reporting"),

            new RoleTemplate(CrmAdministratorTemplate, "crm", "CRM Administrator"),
            new RoleTemplate(CrmOperatorTemplate, "crm", "CRM Operator"),

            new RoleTemplate(ChatParticipantTemplate, "chat", "Chat Participant"),

            new RoleTemplate(OrganizationAdministratorTemplate, AccessProductId, "Organization Administrator"),
            new RoleTemplate(AccessAuditorTemplate, AccessProductId, "Access Auditor")
        ],

        RoleTemplatePermissions =
        [
            new RoleTemplatePermission(HrManagerTemplate, "hr.profile.read"),
            new RoleTemplatePermission(HrManagerTemplate, "hr.employee.list"),
            new RoleTemplatePermission(HrManagerTemplate, "hr.employee.read"),
            new RoleTemplatePermission(HrManagerTemplate, "hr.employee.update"),
            new RoleTemplatePermission(HrManagerTemplate, "hr.vacation.approve"),
            new RoleTemplatePermission(HrManagerTemplate, "hr.report.read"),

            new RoleTemplatePermission(HrViewerTemplate, "hr.profile.read"),
            new RoleTemplatePermission(HrViewerTemplate, "hr.employee.list"),
            new RoleTemplatePermission(HrViewerTemplate, "hr.employee.read"),

            new RoleTemplatePermission(HrBrandReportingTemplate, "hr.brand-report.read"),

            new RoleTemplatePermission(CrmAdministratorTemplate, "crm.customer.list"),
            new RoleTemplatePermission(CrmAdministratorTemplate, "crm.customer.read"),
            new RoleTemplatePermission(CrmAdministratorTemplate, "crm.customer.create"),
            new RoleTemplatePermission(CrmAdministratorTemplate, "crm.customer.update"),

            new RoleTemplatePermission(CrmOperatorTemplate, "crm.customer.list"),
            new RoleTemplatePermission(CrmOperatorTemplate, "crm.customer.read"),

            new RoleTemplatePermission(ChatParticipantTemplate, "chat.message.read"),
            new RoleTemplatePermission(ChatParticipantTemplate, "chat.message.send"),

            new RoleTemplatePermission(OrganizationAdministratorTemplate, AdministrativePermissions.DirectoryRead),
            new RoleTemplatePermission(OrganizationAdministratorTemplate, AdministrativePermissions.GroupManage),
            new RoleTemplatePermission(OrganizationAdministratorTemplate, AdministrativePermissions.RoleManage),
            new RoleTemplatePermission(OrganizationAdministratorTemplate, AdministrativePermissions.PermissionManage),
            new RoleTemplatePermission(OrganizationAdministratorTemplate, AdministrativePermissions.AssignmentManage),
            new RoleTemplatePermission(OrganizationAdministratorTemplate, AdministrativePermissions.ScopeManage),
            new RoleTemplatePermission(OrganizationAdministratorTemplate, AdministrativePermissions.AuditRead),

            // Read without write: an auditor can see the configuration and its history, and
            // change neither.
            new RoleTemplatePermission(AccessAuditorTemplate, AdministrativePermissions.DirectoryRead),
            new RoleTemplatePermission(AccessAuditorTemplate, AdministrativePermissions.AuditRead)
        ],

        // ---- which organization may use which product -----------------------------------------
        //
        // Chat is deliberately enabled for org-a only: a product one organization has and another
        // does not is the case the whole OrganizationProduct relationship exists for.
        //
        // The access product is enabled everywhere, including for the disabled org-c. It carries
        // the administrative permissions themselves, so making it a business subscription would
        // make administration depend on the very thing administration is used to configure.
        OrganizationProducts =
        [
            new OrganizationProduct("org-a", AccessProductId, EntityStatus.Active),
            new OrganizationProduct("org-a", "hr", EntityStatus.Active),
            new OrganizationProduct("org-a", "crm", EntityStatus.Active),
            new OrganizationProduct("org-a", "chat", EntityStatus.Active),

            new OrganizationProduct("org-b", AccessProductId, EntityStatus.Active),
            new OrganizationProduct("org-b", "hr", EntityStatus.Active),
            new OrganizationProduct("org-b", "crm", EntityStatus.Active),

            new OrganizationProduct("org-c", AccessProductId, EntityStatus.Active)
        ],

        // ---- roles, owned by exactly one organization and one product -------------------------
        //
        // Every role below belongs to one organization. There is no shared role: the CRM
        // Administrator of org-a and the CRM Administrator of org-b are different rows with
        // different permission sets, and editing one cannot touch the other. That is the whole
        // point of the OrganizationId.
        //
        // Default roles were provisioned from the templates above and name the template they came
        // from, so re-enabling a product finds the existing instance instead of making a second.
        Roles =
        [
            // org-a
            new Role("role-a-hr-manager", "HR Manager", "hr", "org-a", RoleType.Default, HrManagerTemplate),
            new Role("role-a-hr-viewer", "HR Viewer", "hr", "org-a", RoleType.Default, HrViewerTemplate),
            new Role("role-a-hr-brand-reporting", "HR Brand Reporting", "hr", "org-a", RoleType.Default, HrBrandReportingTemplate),
            new Role("role-a-crm-administrator", "CRM Administrator", "crm", "org-a", RoleType.Default, CrmAdministratorTemplate),
            new Role("role-a-crm-operator", "CRM Operator", "crm", "org-a", RoleType.Default, CrmOperatorTemplate),
            new Role("role-a-chat-participant", "Chat Participant", "chat", "org-a", RoleType.Default, ChatParticipantTemplate),
            new Role("role-a-access-admin", "Organization Administrator", AccessProductId, "org-a", RoleType.Default, OrganizationAdministratorTemplate),
            new Role("role-a-access-auditor", "Access Auditor", AccessProductId, "org-a", RoleType.Default, AccessAuditorTemplate),

            // A Custom role of org-a. The same name exists in org-b with a different permission
            // set; the two are independent.
            new Role("role-a-crm-sales-manager", "Sales Manager", "crm", "org-a", RoleType.Custom),

            // org-b. No Chat role: Chat is not enabled for org-b.
            new Role("role-b-hr-manager", "HR Manager", "hr", "org-b", RoleType.Default, HrManagerTemplate),
            new Role("role-b-hr-viewer", "HR Viewer", "hr", "org-b", RoleType.Default, HrViewerTemplate),
            new Role("role-b-hr-brand-reporting", "HR Brand Reporting", "hr", "org-b", RoleType.Default, HrBrandReportingTemplate),
            new Role("role-b-crm-administrator", "CRM Administrator", "crm", "org-b", RoleType.Default, CrmAdministratorTemplate),
            new Role("role-b-crm-operator", "CRM Operator", "crm", "org-b", RoleType.Default, CrmOperatorTemplate),
            new Role("role-b-access-admin", "Organization Administrator", AccessProductId, "org-b", RoleType.Default, OrganizationAdministratorTemplate),
            new Role("role-b-access-auditor", "Access Auditor", AccessProductId, "org-b", RoleType.Default, AccessAuditorTemplate),

            new Role("role-b-crm-sales-manager", "Sales Manager", "crm", "org-b", RoleType.Custom)
        ],

        RolePermissions =
        [
            // --- org-a -------------------------------------------------------------------------
            new RolePermission("role-a-hr-manager", "hr.profile.read"),
            new RolePermission("role-a-hr-manager", "hr.employee.list"),
            new RolePermission("role-a-hr-manager", "hr.employee.read"),
            new RolePermission("role-a-hr-manager", "hr.employee.update"),
            new RolePermission("role-a-hr-manager", "hr.vacation.approve"),
            new RolePermission("role-a-hr-manager", "hr.report.read"),

            new RolePermission("role-a-hr-viewer", "hr.profile.read"),
            new RolePermission("role-a-hr-viewer", "hr.employee.list"),
            new RolePermission("role-a-hr-viewer", "hr.employee.read"),

            new RolePermission("role-a-hr-brand-reporting", "hr.brand-report.read"),

            new RolePermission("role-a-crm-administrator", "crm.customer.list"),
            new RolePermission("role-a-crm-administrator", "crm.customer.read"),
            new RolePermission("role-a-crm-administrator", "crm.customer.create"),
            new RolePermission("role-a-crm-administrator", "crm.customer.update"),

            new RolePermission("role-a-crm-operator", "crm.customer.list"),
            new RolePermission("role-a-crm-operator", "crm.customer.read"),

            new RolePermission("role-a-chat-participant", "chat.message.read"),
            new RolePermission("role-a-chat-participant", "chat.message.send"),

            new RolePermission("role-a-access-admin", AdministrativePermissions.DirectoryRead),
            new RolePermission("role-a-access-admin", AdministrativePermissions.GroupManage),
            new RolePermission("role-a-access-admin", AdministrativePermissions.RoleManage),
            new RolePermission("role-a-access-admin", AdministrativePermissions.PermissionManage),
            new RolePermission("role-a-access-admin", AdministrativePermissions.AssignmentManage),
            new RolePermission("role-a-access-admin", AdministrativePermissions.ScopeManage),
            new RolePermission("role-a-access-admin", AdministrativePermissions.AuditRead),

            new RolePermission("role-a-access-auditor", AdministrativePermissions.DirectoryRead),
            new RolePermission("role-a-access-auditor", AdministrativePermissions.AuditRead),

            // The Sales Manager of org-a: read, create and update.
            new RolePermission("role-a-crm-sales-manager", "crm.customer.read"),
            new RolePermission("role-a-crm-sales-manager", "crm.customer.create"),
            new RolePermission("role-a-crm-sales-manager", "crm.customer.update"),

            // --- org-b -------------------------------------------------------------------------
            new RolePermission("role-b-hr-manager", "hr.profile.read"),
            new RolePermission("role-b-hr-manager", "hr.employee.list"),
            new RolePermission("role-b-hr-manager", "hr.employee.read"),
            new RolePermission("role-b-hr-manager", "hr.employee.update"),
            new RolePermission("role-b-hr-manager", "hr.vacation.approve"),
            new RolePermission("role-b-hr-manager", "hr.report.read"),

            new RolePermission("role-b-hr-viewer", "hr.profile.read"),
            new RolePermission("role-b-hr-viewer", "hr.employee.list"),
            new RolePermission("role-b-hr-viewer", "hr.employee.read"),

            new RolePermission("role-b-hr-brand-reporting", "hr.brand-report.read"),

            new RolePermission("role-b-crm-administrator", "crm.customer.list"),
            new RolePermission("role-b-crm-administrator", "crm.customer.read"),
            new RolePermission("role-b-crm-administrator", "crm.customer.create"),
            new RolePermission("role-b-crm-administrator", "crm.customer.update"),

            new RolePermission("role-b-crm-operator", "crm.customer.list"),
            new RolePermission("role-b-crm-operator", "crm.customer.read"),

            new RolePermission("role-b-access-admin", AdministrativePermissions.DirectoryRead),
            new RolePermission("role-b-access-admin", AdministrativePermissions.GroupManage),
            new RolePermission("role-b-access-admin", AdministrativePermissions.RoleManage),
            new RolePermission("role-b-access-admin", AdministrativePermissions.PermissionManage),
            new RolePermission("role-b-access-admin", AdministrativePermissions.AssignmentManage),
            new RolePermission("role-b-access-admin", AdministrativePermissions.ScopeManage),
            new RolePermission("role-b-access-admin", AdministrativePermissions.AuditRead),

            new RolePermission("role-b-access-auditor", AdministrativePermissions.DirectoryRead),
            new RolePermission("role-b-access-auditor", AdministrativePermissions.AuditRead),

            // The Sales Manager of org-b carries a DIFFERENT set from the one in org-a: same
            // name, independent role, and neither administrator can change the other.
            new RolePermission("role-b-crm-sales-manager", "crm.customer.list"),
            new RolePermission("role-b-crm-sales-manager", "crm.customer.read")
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
            new Group("grp-a-hr-leadership", "HR for the leadership circle (A)", "hr", "org-a"),

            new Group("grp-a-chat-users", "Chat Users (A)", "chat", "org-a"),
            new Group("grp-a-access-managers", "Access Managers (A)", AccessProductId, "org-a"),
            new Group("grp-b-access-managers", "Access Managers (B)", AccessProductId, "org-b")
        ],

        GroupMemberships =
        [
            new GroupMembership("mem-nino-a", "grp-a-hr-managers"),
            new GroupMembership("mem-nino-a", "grp-a-crm-operators"),

            new GroupMembership("mem-giorgi-a", "grp-a-hr-viewers"),

            new GroupMembership("mem-mariam-b", "grp-b-hr-managers"),

            // Two groups in the same organization and product.
            new GroupMembership("mem-dato-a", "grp-a-crm-admins"),
            new GroupMembership("mem-dato-a", "grp-a-crm-operators"),
            new GroupMembership("mem-dato-b", "grp-b-crm-admins"),

            new GroupMembership("mem-tamar-a", "grp-a-hr-managers-unscoped"),

            // Zura holds the permission through one assignment and a scope through another. The two
            // must not be combined; see the engine.
            new GroupMembership("mem-zura-a", "grp-a-hr-managers-unscoped"),
            new GroupMembership("mem-zura-a", "grp-a-hr-viewers"),

            new GroupMembership("mem-ilia-a", "grp-a-hr-self-service"),

            // Ana holds a complete, scoped HR Manager assignment and is still refused, because she is
            // disabled.
            new GroupMembership("mem-ana-a", "grp-a-hr-dormant"),

            // Chat has its own population. No HR user is in it.
            new GroupMembership("mem-levan-a", "grp-a-chat-users"),

            new GroupMembership("mem-rusudan-a", "grp-a-hr-eng-unit"),
            new GroupMembership("mem-vano-a", "grp-a-hr-eng-tree"),
            new GroupMembership("mem-mindia-a", "grp-a-hr-leadership"),

            new GroupMembership("mem-keti-a", "grp-a-access-managers"),
            new GroupMembership("mem-vato-b", "grp-b-access-managers")
        ],

        Assignments =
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

            new Assignment("assignment-a-crm-admin", "org-a", "grp-a-crm-admins", "role-a-crm-administrator"),
            new Assignment("assignment-a-crm-operator", "org-a", "grp-a-crm-operators", "role-a-crm-operator"),
            new Assignment("assignment-b-crm-admin", "org-b", "grp-b-crm-admins", "role-b-crm-administrator"),

            new Assignment("assignment-a-hr-eng-unit", "org-a", "grp-a-hr-eng-unit", "role-a-hr-manager"),
            new Assignment("assignment-a-hr-eng-tree", "org-a", "grp-a-hr-eng-tree", "role-a-hr-manager"),
            new Assignment("assignment-a-hr-leadership", "org-a", "grp-a-hr-leadership", "role-a-hr-manager"),

            new Assignment("assignment-a-chat", "org-a", "grp-a-chat-users", "role-a-chat-participant"),

            new Assignment("assignment-a-access-manager", "org-a", "grp-a-access-managers", "role-a-access-admin"),
            new Assignment("assignment-b-access-manager", "org-b", "grp-b-access-managers", "role-b-access-admin")
        ],

        AssignmentScopes =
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

            // One unit. Reaches Engineering's own people and stops there.
            new AssignmentScope("scope-a-hr-eng-unit", "assignment-a-hr-eng-unit", ScopeKind.DirectoryGroup, "dg-a-engineering"),

            // The same unit including everything beneath it. Identical mechanism, different
            // prepared group: the directory put Platform's people in this one.
            new AssignmentScope("scope-a-hr-eng-tree", "assignment-a-hr-eng-tree", ScopeKind.DirectoryGroup, "dg-a-engineering-tree"),

            // A group that is not a unit at all.
            new AssignmentScope("scope-a-hr-leadership", "assignment-a-hr-leadership", ScopeKind.DirectoryGroup, "dg-a-leadership"),

            // HR Managers (B) reach everyone in their own organization, and every brand of it.
            new AssignmentScope("scope-b-hr-manager-all", "assignment-b-hr-manager", ScopeKind.EveryoneInOrganization, null),
            new AssignmentScope("scope-b-hr-brand-all", "assignment-b-hr-brand-reporting", ScopeKind.AllBrandsOfOrganization, null)

            // assignment-a-hr-manager-unscoped deliberately has no rows: the permission is held, the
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
