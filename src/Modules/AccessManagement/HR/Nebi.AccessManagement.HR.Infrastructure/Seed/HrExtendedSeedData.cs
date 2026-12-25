using Nebi.AccessManagement.HR.Core.Domain.Catalog;
using Nebi.AccessManagement.MockData.Development;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using static Nebi.AccessManagement.HR.Core.Domain.Catalog.HrPermissionCatalog;
using static Nebi.AccessManagement.MockData.Development.ExtendedDirectory;

namespace Nebi.AccessManagement.HR.Infrastructure.Seed;

/// <summary>
/// HR's part of the <see cref="SeedProfile.Extended"/> dataset: organizational hierarchies for
/// five organizations (Nebi Georgia extended, Nebi Europe, Nebi Armenia, Nebi Turkey and the
/// retained Nebi Archive), the directory groups the hierarchy is published as, employees at every
/// level, organization-local custom roles, and the groups, assignments and reaches of the named
/// managers of <see cref="ExtendedDirectory"/>.
/// </summary>
/// <remarks>
/// <para>
/// Added on top of <see cref="HrSeedData"/>. The Minimal units of org-a (Finance, IT, Engineering,
/// Platform) and their employees stay exactly as they are; the extended hierarchy grows around
/// them: Accounting, Payroll and Financial Reporting under Finance, Backend (with Payments and
/// Integrations), Frontend, DevOps and QA under Engineering beside the existing Platform unit,
/// and new top-level units. The existing subtree group <c>dg-a-engineering-tree</c> receives the
/// new Engineering descendants as additional members, so "Engineering with descendants" keeps
/// meaning the whole subtree.
/// </para>
/// <para>
/// A department has no parent column in the model; the hierarchy exists only as the directory
/// publishes it — one group per unit and one per unit-with-descendants — exactly as the engine
/// consumes it. Same-named units exist in several organizations on purpose.
/// </para>
/// </remarks>
public static class HrExtendedSeedData
{
    public const string ProductId = HrSeedData.ProductId;

    // ---- the hierarchy ---------------------------------------------------------------------------

    private sealed record Unit(string OrganizationId, string Slug, string Name, string? Parent, int Headcount, string[] LinkedUsers, bool Existing = false);

    private const string A = OrgA;
    private const string B = OrgB;
    private const string AM = OrgArmenia;
    private const string TR = OrgTurkey;
    private const string C = OrgArchive;

    /// <summary>
    /// Every unit of every organization. <c>Existing</c> units come from the Minimal seed and keep
    /// their department and unit-group identifiers (<c>dept-a-finance</c>, <c>dg-a-finance</c> …);
    /// their employees are not re-created, only their new descendants are.
    /// </summary>
    private static readonly Unit[] Units =
    [
        // ---- Nebi Georgia (org-a): the brief's hierarchy around the Minimal units ----
        new(A, "management", "Management", null, 3, [HrAdministratorA]),
        new(A, "finance", "Finance", null, 0, [], Existing: true),
        new(A, "accounting", "Accounting", "finance", 5, [FinanceManagerA]),
        new(A, "payroll", "Payroll", "finance", 4, [PayrollViewerA, ScenarioA]),
        new(A, "financial-reporting", "Financial Reporting", "finance", 3, [ReportingSpecialistA]),
        new(A, "engineering", "Engineering", null, 0, [], Existing: true),
        new(A, "platform", "Platform", "engineering", 0, [], Existing: true),
        new(A, "backend", "Backend", "engineering", 4, [EngineeringManagerA]),
        new(A, "payments", "Payments", "backend", 7, [ScenarioD]),
        new(A, "integrations", "Integrations", "backend", 6, [ScenarioH]),
        new(A, "frontend", "Frontend", "engineering", 8, [DualUnitManagerA]),
        new(A, "devops", "DevOps", "engineering", 3, [SelfServiceEmployeeA]),
        new(A, "qa", "QA", "engineering", 7, [ScenarioF]),
        new(A, "it", "IT", null, 0, [], Existing: true),
        new(A, "human-resources", "Human Resources", null, 2, [RecruitmentManagerA]),
        new(A, "recruitment", "Recruitment", "human-resources", 4, [ScenarioB]),
        new(A, "administration", "Administration", "human-resources", 3, [ScenarioG]),
        new(A, "sales", "Sales", null, 2, [ExplicitApproverA]),
        new(A, "domestic", "Domestic", "sales", 9, [ScenarioE]),
        new(A, "international", "International", "sales", 5, [TikitoOperatorOneBrandA]),
        new(A, "customer-support", "Customer Support", null, 2, [SupportTeamLeadA]),
        new(A, "support-l1", "Level 1", "customer-support", 12, [ChatReadOnlyA, TikitoViewerA]),
        new(A, "support-l2", "Level 2", "customer-support", 5, [ChatModeratorA, TikitoOperatorManyBrandsA]),

        // ---- Nebi Europe (org-b) ----
        new(B, "finance", "Finance", null, 0, [], Existing: true),
        new(B, "accounting", "Accounting", "finance", 6, [HrFinanceManagerB]),
        new(B, "engineering", "Engineering", null, 14, [HrEngineeringManagerB, ScenarioB]),
        new(B, "sales", "Sales", null, 10, [ScenarioG, TikitoOperatorB]),
        new(B, "operations", "Operations", null, 12, [CrmOperatorB]),

        // ---- Nebi Armenia (org-am) ----
        new(AM, "management", "Management", null, 3, [HrAdministratorArmenia]),
        new(AM, "finance", "Finance", null, 2, [HrFinanceManagerArmenia]),
        new(AM, "accounting", "Accounting", "finance", 7, []),
        new(AM, "engineering", "Engineering", null, 16, [ChatSenderArmenia]),
        new(AM, "customer-support", "Customer Support", null, 12, [ChatReadOnlyArmenia, ChatModeratorArmenia]),

        // ---- Nebi Turkey (org-tr) ----
        new(TR, "management", "Management", null, 3, [HrAdministratorTurkey]),
        new(TR, "finance", "Finance", null, 2, [HrFinanceManagerTurkey]),
        new(TR, "accounting", "Accounting", "finance", 8, []),
        new(TR, "payroll", "Payroll", "finance", 4, []),
        new(TR, "engineering", "Engineering", null, 2, [HrEngineeringManagerTurkey]),
        new(TR, "backend", "Backend", "engineering", 12, [TikitoOperatorTurkey]),
        new(TR, "frontend", "Frontend", "engineering", 9, [TikitoReviewerTurkey]),
        new(TR, "sales", "Sales", null, 11, [CrmOperatorTurkey, CrmViewerTurkey]),
        new(TR, "human-resources", "Human Resources", null, 5, [ChatModeratorTurkey]),

        // ---- Nebi Archive (org-c, disabled organization; retained directory) ----
        new(C, "finance", "Finance", null, 4, [HrManagerArchive]),
        new(C, "operations", "Operations", null, 7, [TikitoOperatorArchive])
    ];

    private static readonly string[] EmployeeFirst = ["Teimuraz", "Marine", "Irakli", "Nestan", "Beso", "Sophio", "Dimitri", "Keti", "Avto", "Lali", "Soso", "Nana", "Vaja", "Tea", "Zurab", "Ia", "Gigi", "Nino", "Koba", "Maka", "Jaba", "Tamuna", "Kote", "Lia", "Rezo", "Eteri", "Tengiz", "Magda", "Amiran", "Dali"];
    private static readonly string[] EmployeeLast = ["Beridze", "Gelashvili", "Maisuradze", "Kapanadze", "Tsereteli", "Gogoladze", "Nikoladze", "Chubinidze", "Kiknadze", "Shengelia", "Mikeladze", "Kvirikashvili", "Tsiklauri", "Japaridze", "Gigauri", "Abashidze", "Lomidze", "Mchedlishvili", "Topuria", "Chikovani", "Nozadze", "Saluashvili", "Chkheidze", "Khutsishvili"];

    private static string Suffix(string organizationId) => organizationId["org-".Length..];

    private static string DepartmentId(Unit unit) => $"dept-{Suffix(unit.OrganizationId)}-{unit.Slug}";

    private static string UnitGroupId(Unit unit) => $"dg-{Suffix(unit.OrganizationId)}-{unit.Slug}";

    private static string TreeGroupId(Unit unit) => $"dg-{Suffix(unit.OrganizationId)}-{unit.Slug}-tree";

    private static Unit UnitOf(string organizationId, string slug) => Units.Single(unit => unit.OrganizationId == organizationId && unit.Slug == slug);

    private static IEnumerable<Unit> Descendants(Unit unit)
        => Units.Where(candidate => candidate.OrganizationId == unit.OrganizationId && IsBelow(candidate, unit));

    private static bool IsBelow(Unit candidate, Unit ancestor)
    {
        for (var current = candidate; current is not null; current = current.Parent is null ? null : UnitOf(current.OrganizationId, current.Parent))
        {
            if (current == ancestor) return true;
        }

        return false;
    }

    /// <summary>Deterministic employees per unit; the first ones are linked to the unit's named users.</summary>
    private static IReadOnlyList<Employee> EmployeesOf(Unit unit)
    {
        var employees = new List<Employee>();
        var baseIndex = Array.IndexOf(Units, unit) * 7;
        for (var i = 0; i < unit.Headcount; i++)
        {
            var linked = i < unit.LinkedUsers.Length ? unit.LinkedUsers[i] : null;
            var name = linked is not null
                ? ExtendedDirectory.Find(linked).DisplayName
                : $"{EmployeeFirst[(baseIndex + i) % EmployeeFirst.Length]} {EmployeeLast[(baseIndex * 3 + i * 5) % EmployeeLast.Length]}";
            employees.Add(new Employee($"emp-{Suffix(unit.OrganizationId)}-{unit.Slug}-{i + 1}", unit.OrganizationId, DepartmentId(unit), name, linked));
        }

        return employees;
    }

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<Employee>> EmployeesByUnit =
        Units.ToDictionary(UnitGroupId, EmployeesOf);

    /// <summary>The first employee of a unit (the one linked to its first named user, where there is one).</summary>
    public static string EmployeeOf(string organizationId, string slug, int ordinal = 1) => $"emp-{Suffix(organizationId)}-{slug}-{ordinal}";

    /// <summary>Employee rows of the Minimal units that the new subtree groups must also contain.</summary>
    private static readonly IReadOnlyDictionary<string, string[]> MinimalUnitEmployees = new Dictionary<string, string[]>
    {
        ["dg-a-finance"] = ["emp-a-finance-1", "emp-a-finance-2"],
        ["dg-a-engineering"] = ["emp-a-eng-1", "emp-a-eng-lead"],
        ["dg-a-platform"] = ["emp-a-platform-1"],
        ["dg-a-it"] = ["emp-a-it-1", "emp-a-it-self"],
        ["dg-b-finance"] = ["emp-b-finance-1"]
    };

    private static IEnumerable<string> EmployeeIdsOf(Unit unit)
        => unit.Existing
            ? MinimalUnitEmployees.TryGetValue(UnitGroupId(unit), out var ids) ? ids : []
            : EmployeesByUnit[UnitGroupId(unit)].Select(employee => employee.EmployeeId);

    public static IReadOnlyList<Department> Departments =>
        [.. Units.Where(unit => !unit.Existing).Select(unit => new Department(DepartmentId(unit), unit.OrganizationId, unit.Name))];

    public static IReadOnlyList<Employee> Employees => [.. Units.Where(unit => !unit.Existing).SelectMany(EmployeesOf)];

    /// <summary>
    /// One unit group per new unit, one subtree group per unit that has children (the Minimal
    /// <c>dg-a-engineering-tree</c> already exists and is only extended), and a few standing groups
    /// that are not units at all.
    /// </summary>
    public static IReadOnlyList<DirectoryGroup> DirectoryGroups =>
    [
        .. Units.Where(unit => !unit.Existing).Select(unit => new DirectoryGroup(UnitGroupId(unit), unit.OrganizationId, unit.Name, DirectoryGroupKind.OrganizationalUnit)),
        .. Units.Where(unit => Units.Any(child => child.Parent == unit.Slug && child.OrganizationId == unit.OrganizationId) && TreeGroupId(unit) != "dg-a-engineering-tree")
            .Select(unit => new DirectoryGroup(TreeGroupId(unit), unit.OrganizationId, $"{unit.Name} and below", DirectoryGroupKind.OrganizationalUnitWithDescendants)),
        new DirectoryGroup("dg-a-fire-wardens", A, "Fire wardens", DirectoryGroupKind.Group),
        new DirectoryGroup("dg-a-mentors", A, "Mentoring circle", DirectoryGroupKind.Group),
        new DirectoryGroup("dg-a-payroll-committee", A, "Payroll committee", DirectoryGroupKind.Group),
        new DirectoryGroup("dg-tr-works-council", TR, "Works council", DirectoryGroupKind.Group),
        new DirectoryGroup("dg-am-first-aiders", AM, "First aiders", DirectoryGroupKind.Group)
    ];

    public static IReadOnlyList<DirectoryGroupMember> DirectoryGroupMembers
    {
        get
        {
            var rows = new List<DirectoryGroupMember>();

            // Unit groups of new units.
            foreach (var unit in Units.Where(unit => !unit.Existing))
            {
                rows.AddRange(EmployeeIdsOf(unit).Select(id => new DirectoryGroupMember(UnitGroupId(unit), id)));
            }

            // Subtree groups: the unit's own people and everybody beneath. The Minimal engineering
            // subtree already holds the Minimal engineering people; it gains the new descendants.
            foreach (var unit in Units.Where(unit => Units.Any(child => child.Parent == unit.Slug && child.OrganizationId == unit.OrganizationId)))
            {
                var tree = TreeGroupId(unit);
                var members = Descendants(unit).SelectMany(EmployeeIdsOf);
                if (tree == "dg-a-engineering-tree")
                {
                    members = members.Except(["emp-a-eng-1", "emp-a-eng-lead", "emp-a-platform-1"], StringComparer.Ordinal);
                }

                rows.AddRange(members.Select(id => new DirectoryGroupMember(tree, id)));
            }

            // Standing groups across units.
            rows.AddRange(new[] { EmployeeOf(A, "accounting", 2), EmployeeOf(A, "backend", 2), EmployeeOf(A, "support-l1", 3), EmployeeOf(A, "domestic", 2) }
                .Select(id => new DirectoryGroupMember("dg-a-fire-wardens", id)));
            rows.AddRange(new[] { EmployeeOf(A, "accounting", 1), EmployeeOf(A, "backend", 1), EmployeeOf(A, "frontend", 1), EmployeeOf(A, "qa", 2), "emp-a-eng-lead" }
                .Select(id => new DirectoryGroupMember("dg-a-mentors", id)));
            rows.AddRange(new[] { EmployeeOf(A, "payroll", 1), EmployeeOf(A, "payroll", 2), EmployeeOf(A, "management", 2) }
                .Select(id => new DirectoryGroupMember("dg-a-payroll-committee", id)));
            rows.AddRange(new[] { EmployeeOf(TR, "backend", 2), EmployeeOf(TR, "sales", 3), EmployeeOf(TR, "human-resources", 2) }
                .Select(id => new DirectoryGroupMember("dg-tr-works-council", id)));
            rows.AddRange(new[] { EmployeeOf(AM, "engineering", 2), EmployeeOf(AM, "customer-support", 2) }
                .Select(id => new DirectoryGroupMember("dg-am-first-aiders", id)));

            return rows;
        }
    }

    // ---- subscriptions and roles -------------------------------------------------------------------

    public static IReadOnlyList<OrganizationProduct> OrganizationProducts =>
    [
        new OrganizationProduct(AM, ProductId, EntityStatus.Active),
        new OrganizationProduct(TR, ProductId, EntityStatus.Active),
        // Previously active, now switched off: configuration below it is retained.
        new OrganizationProduct(OrgAzerbaijan, ProductId, EntityStatus.Disabled),
        // The disabled organization keeps its subscription row too.
        new OrganizationProduct(C, ProductId, EntityStatus.Active)
    ];

    public static IReadOnlyList<OrganizationProductBrand> OrganizationProductBrands
        => ExtendedBrands.AvailabilityRows(ProductId, brand => brand.Hr);

    private static readonly string[] CustomRoleOrganizations = [A, B, AM, TR];

    private static readonly (string Slug, string Name, string[] Keys)[] CustomRoles =
    [
        ("finance-approver", "Finance Approver", [ProfileRead, EmployeeList, EmployeeRead, VacationApprove]),
        ("payroll-viewer", "Payroll Viewer", [ProfileRead, EmployeeList, EmployeeRead]),
        ("recruitment-manager", "Recruitment Manager", [ProfileRead, EmployeeList, EmployeeRead, EmployeeUpdate]),
        ("engineering-team-lead", "Engineering Team Lead", [ProfileRead, EmployeeList, EmployeeRead, EmployeeUpdate, VacationApprove]),
        ("hr-reporting-specialist", "HR Reporting Specialist", [ProfileRead, ReportRead, BrandReportRead])
    ];

    private static string RoleId(string organizationId, string slug) => $"role-{Suffix(organizationId)}-hr-{slug}";

    public static IReadOnlyList<Role> Roles =>
    [
        // Default roles of the organizations that have HR in the extended profile (org-a and org-b have theirs in Minimal).
        .. new[] { AM, TR, OrgAzerbaijan, C }.SelectMany(org => new[]
        {
            new Role(RoleId(org, "manager"), "HR Manager", ProductId, org, RoleType.Default, HrDefaultRoleTemplates.Manager),
            new Role(RoleId(org, "viewer"), "HR Viewer", ProductId, org, RoleType.Default, HrDefaultRoleTemplates.Viewer),
            new Role(RoleId(org, "brand-reporting"), "HR Brand Reporting", ProductId, org, RoleType.Default, HrDefaultRoleTemplates.BrandReporting)
        }),
        // Organization-local custom roles: the same five names in four organizations, independently configurable.
        .. CustomRoleOrganizations.SelectMany(org => CustomRoles.Select(role => new Role(RoleId(org, role.Slug), role.Name, ProductId, org)))
    ];

    public static IReadOnlyList<RolePermission> RolePermissions =>
    [
        .. new[] { AM, TR, OrgAzerbaijan, C }.SelectMany(org => HrSeedData.RoleTemplatePermissions.Select(link =>
            new RolePermission(RoleId(org, link.TemplateRoleId switch
            {
                HrDefaultRoleTemplates.Manager => "manager",
                HrDefaultRoleTemplates.Viewer => "viewer",
                _ => "brand-reporting"
            }), link.PermissionKey))),
        .. CustomRoleOrganizations.SelectMany(org => CustomRoles.SelectMany(role => role.Keys.Select(key => new RolePermission(RoleId(org, role.Slug), key)))),
        // Nebi Europe customises its Finance Approver: no listing, approvals only. Same name, different set.
        .. new[] { new RolePermission(RoleId(B, "finance-approver"), EmployeeUpdate) }
    ];

    // ---- groups, memberships, assignments, reaches ----------------------------------------------------

    private sealed record Grant(
        string GroupId,
        string GroupName,
        string OrganizationId,
        string[] Members,
        (string RoleId, string AssignmentId, (ScopeKind Kind, string? Value)[] Scopes)[] Assignments);

    private static (ScopeKind, string?) Dg(string id) => (ScopeKind.DirectoryGroup, id);
    private static (ScopeKind, string?) PersonRow(string id) => (ScopeKind.Person, id);
    private static readonly (ScopeKind, string?) Everyone = (ScopeKind.EveryoneInOrganization, null);
    private static readonly (ScopeKind, string?) SelfRow = (ScopeKind.Self, null);
    private static (ScopeKind, string?) BrandRow(string id) => (ScopeKind.Brand, id);
    private static readonly (ScopeKind, string?) AllBrands = (ScopeKind.AllBrandsOfOrganization, null);

    /// <summary>One explicit Person row per employee of the named units — the "line manager with named reports" reach.</summary>
    private static (ScopeKind, string?)[] PersonRows(string organizationId, params string[] slugs)
        => [.. slugs.SelectMany(slug => EmployeeIdsOf(UnitOf(organizationId, slug))).Select(PersonRow)];

    private static string[] StaffA => [.. ActiveStaffOf(A)];
    private static string[] StaffB => [.. ActiveStaffOf(B)];
    private static string[] StaffAm => [.. ActiveStaffOf(AM)];
    private static string[] StaffTr => [.. ActiveStaffOf(TR)];

    private static IReadOnlyList<Grant> Grants =>
    [
        // ---- org-a ----
        new("grp-a-hr-administrators", "HR Administrators (A)", A, [HrAdministratorA, ScenarioB],
            [("role-a-hr-manager", "assignment-a-hr-administrators", [Everyone]),
             ("role-a-hr-brand-reporting", "assignment-a-hr-administrators-brands", [AllBrands])]),
        new("grp-a-finance-approvers", "Finance Approvers (A)", A, [FinanceManagerA],
            [(RoleId(A, "finance-approver"), "assignment-a-finance-approvers", [Dg("dg-a-finance-tree")])]),
        new("grp-a-engineering-leads", "Engineering Team Leads (A)", A, [EngineeringManagerA],
            [(RoleId(A, "engineering-team-lead"), "assignment-a-engineering-leads", [Dg("dg-a-engineering-tree")])]),
        new("grp-a-dual-unit-approvers", "Finance and Engineering Approvers (A)", A, [DualUnitManagerA],
            [(RoleId(A, "finance-approver"), "assignment-a-dual-unit-approvers", [Dg("dg-a-finance-tree"), Dg("dg-a-engineering-tree")])]),
        new("grp-a-explicit-approvers", "Named-employee Approvers (A)", A, [ExplicitApproverA],
            [(RoleId(A, "finance-approver"), "assignment-a-explicit-approvers", [PersonRow(EmployeeOf(A, "payroll", 2))]),
             ("role-a-hr-viewer", "assignment-a-explicit-approvers-view", [PersonRow(EmployeeOf(A, "payroll", 2)), PersonRow(EmployeeOf(A, "payroll", 3)), PersonRow(EmployeeOf(A, "accounting", 4))])]),
        // Line managers with explicitly named reports: one Person row per employee of their units.
        new("grp-a-line-managers-finance", "Line Managers, Finance (A)", A, [.. StaffA.Skip(44).Take(1)],
            [(RoleId(A, "finance-approver"), "assignment-a-line-managers-finance", PersonRows(A, "accounting", "payroll", "financial-reporting"))]),
        new("grp-a-line-managers-engineering", "Line Managers, Engineering (A)", A, [.. StaffA.Skip(45).Take(1)],
            [(RoleId(A, "engineering-team-lead"), "assignment-a-line-managers-engineering", PersonRows(A, "backend", "payments", "integrations", "frontend", "devops", "qa"))]),
        new("grp-a-line-managers-sales", "Line Managers, Sales (A)", A, [.. StaffA.Skip(46).Take(1)],
            [("role-a-hr-viewer", "assignment-a-line-managers-sales", PersonRows(A, "sales", "domestic", "international"))]),
        new("grp-a-line-managers-support", "Line Managers, Customer Support (A)", A, [.. StaffA.Skip(13).Take(1)],
            [("role-a-hr-viewer", "assignment-a-line-managers-support", PersonRows(A, "customer-support", "support-l1", "support-l2"))]),
        new("grp-a-payroll-viewers", "Payroll Viewers (A)", A, [PayrollViewerA, .. StaffA.Take(2)],
            [(RoleId(A, "payroll-viewer"), "assignment-a-payroll-viewers", [Dg("dg-a-payroll")])]),
        new("grp-a-recruitment", "Recruitment (A)", A, [RecruitmentManagerA],
            [(RoleId(A, "recruitment-manager"), "assignment-a-recruitment", [Dg("dg-a-human-resources-tree")])]),
        new("grp-a-hr-reporting", "HR Reporting (A)", A, [ReportingSpecialistA],
            [(RoleId(A, "hr-reporting-specialist"), "assignment-a-hr-reporting", [Everyone, BrandRow("brand-a-1"), BrandRow(ExtendedBrands.BrandA3)])]),
        new("grp-a-support-leads", "Customer Support Leads (A)", A, [SupportTeamLeadA],
            [("role-a-hr-viewer", "assignment-a-support-leads", [Dg("dg-a-customer-support")])]),
        new("grp-a-self-service-extended", "Self Service (A, extended)", A, [SelfServiceEmployeeA, ScenarioF, .. StaffA.Skip(2).Take(12)],
            [("role-a-hr-viewer", "assignment-a-self-service-extended", [SelfRow])]),
        new("grp-a-finance-managers-extended", "Finance Managers (A, extended)", A, [ScenarioA],
            [("role-a-hr-manager", "assignment-a-finance-managers-extended", [Dg("dg-a-finance-tree")])]),
        new("grp-a-finance-readers", "Finance Readers (A)", A, [ScenarioD, .. StaffA.Skip(14).Take(3)],
            [("role-a-hr-viewer", "assignment-a-finance-readers", [Dg("dg-a-finance-tree")]),
             ("role-a-hr-brand-reporting", "assignment-a-finance-readers-brands", [BrandRow("brand-a-2")])]),
        new("grp-a-engineering-editors", "Engineering Editors (A)", A, [ScenarioD],
            [(RoleId(A, "engineering-team-lead"), "assignment-a-engineering-editors", [Dg("dg-a-engineering-tree")])]),
        new("grp-a-hr-viewers-g", "HR Viewers for Lika (A)", A, [ScenarioG],
            [("role-a-hr-viewer", "assignment-a-hr-viewers-g", [SelfRow, Dg("dg-a-administration")])]),
        new("grp-a-mentor-coordinators", "Mentor Coordinators (A)", A, [.. StaffA.Skip(17).Take(2)],
            [("role-a-hr-viewer", "assignment-a-mentor-coordinators", [Dg("dg-a-mentors"), Dg("dg-a-fire-wardens"), PersonRow(EmployeeOf(A, "qa", 1)), PersonRow(EmployeeOf(A, "devops", 2)), PersonRow(EmployeeOf(A, "frontend", 3))])]),
        new("grp-a-sales-leads", "Sales Leads (A)", A, [.. StaffA.Skip(19).Take(2)],
            [(RoleId(A, "finance-approver"), "assignment-a-sales-leads", [Dg("dg-a-sales-tree")]),
             ("role-a-hr-viewer", "assignment-a-sales-leads-view", [Dg("dg-a-sales-tree")])]),
        // Configured permission with no reach at all: held, usable for nothing scoped.
        new("grp-a-approvers-without-reach", "Approvers without reach (A)", A, [.. StaffA.Skip(21).Take(2)],
            [(RoleId(A, "finance-approver"), "assignment-a-approvers-without-reach", [])]),

        // ---- org-b ----
        new("grp-b-finance-approvers", "Finance Approvers (B)", B, [HrFinanceManagerB],
            [(RoleId(B, "finance-approver"), "assignment-b-finance-approvers", [Dg("dg-b-finance-tree")])]),
        new("grp-b-engineering-leads", "Engineering Team Leads (B)", B, [HrEngineeringManagerB],
            [(RoleId(B, "engineering-team-lead"), "assignment-b-engineering-leads", [Dg("dg-b-engineering")])]),
        new("grp-b-hr-employees", "HR Employees (B)", B, [ScenarioB, .. StaffB.Take(10)],
            [("role-b-hr-viewer", "assignment-b-hr-employees", [SelfRow])]),
        new("grp-b-hr-viewers-g", "HR Viewers for Lika (B)", B, [ScenarioG],
            [("role-b-hr-viewer", "assignment-b-hr-viewers-g", [Everyone])]),
        new("grp-b-hr-reporting", "HR Reporting (B)", B, [.. StaffB.Skip(10).Take(2)],
            [(RoleId(B, "hr-reporting-specialist"), "assignment-b-hr-reporting", [Dg("dg-b-operations"), Dg("dg-b-sales"), BrandRow(ExtendedBrands.BrandB2)])]),
        new("grp-b-line-managers", "Line Managers (B)", B, [.. StaffB.Skip(26).Take(2)],
            [(RoleId(B, "engineering-team-lead"), "assignment-b-line-managers", PersonRows(B, "engineering", "sales"))]),

        // ---- org-am ----
        new("grp-am-hr-administrators", "HR Administrators (AM)", AM, [HrAdministratorArmenia],
            [(RoleId(AM, "manager"), "assignment-am-hr-administrators", [Everyone])]),
        new("grp-am-finance-approvers", "Finance Approvers (AM)", AM, [HrFinanceManagerArmenia],
            [(RoleId(AM, "finance-approver"), "assignment-am-finance-approvers", [Dg("dg-am-finance-tree")])]),
        new("grp-am-hr-employees", "HR Employees (AM)", AM, [.. StaffAm.Take(12)],
            [(RoleId(AM, "viewer"), "assignment-am-hr-employees", [SelfRow]),
             (RoleId(AM, "brand-reporting"), "assignment-am-hr-employees-brands", [AllBrands])]),
        new("grp-am-line-managers", "Line Managers (AM)", AM, [.. StaffAm.Skip(23).Take(1)],
            [(RoleId(AM, "finance-approver"), "assignment-am-line-managers", PersonRows(AM, "engineering"))]),
        new("grp-am-hr-reporting", "HR Reporting (AM)", AM, [.. StaffAm.Skip(12).Take(1)],
            [(RoleId(AM, "hr-reporting-specialist"), "assignment-am-hr-reporting", [Dg("dg-am-engineering"), BrandRow(ExtendedBrands.BrandAm1)])]),

        // ---- org-tr ----
        new("grp-tr-hr-administrators", "HR Administrators (TR)", TR, [HrAdministratorTurkey],
            [(RoleId(TR, "manager"), "assignment-tr-hr-administrators", [Everyone]),
             (RoleId(TR, "brand-reporting"), "assignment-tr-hr-administrators-brands", [AllBrands])]),
        new("grp-tr-finance-approvers", "Finance Approvers (TR)", TR, [HrFinanceManagerTurkey],
            [(RoleId(TR, "finance-approver"), "assignment-tr-finance-approvers", [Dg("dg-tr-finance-tree")])]),
        new("grp-tr-engineering-leads", "Engineering Team Leads (TR)", TR, [HrEngineeringManagerTurkey],
            [(RoleId(TR, "engineering-team-lead"), "assignment-tr-engineering-leads", [Dg("dg-tr-engineering-tree")])]),
        new("grp-tr-hr-employees", "HR Employees (TR)", TR, [.. StaffTr.Take(14)],
            [(RoleId(TR, "viewer"), "assignment-tr-hr-employees", [SelfRow]),
             (RoleId(TR, "brand-reporting"), "assignment-tr-hr-employees-brands", [BrandRow(ExtendedBrands.BrandTr1)])]),
        new("grp-tr-line-managers", "Line Managers (TR)", TR, [.. StaffTr.Skip(27).Take(1)],
            [(RoleId(TR, "engineering-team-lead"), "assignment-tr-line-managers", PersonRows(TR, "backend", "frontend"))]),
        new("grp-tr-payroll-viewers", "Payroll Viewers (TR)", TR, [.. StaffTr.Skip(14).Take(2)],
            [(RoleId(TR, "payroll-viewer"), "assignment-tr-payroll-viewers", [Dg("dg-tr-payroll"), PersonRow(EmployeeOf(TR, "accounting", 1))])]),

        // ---- org-c (disabled organization; retained) ----
        new("grp-c-hr-managers", "HR Managers (C)", C, [HrManagerArchive],
            [(RoleId(C, "manager"), "assignment-c-hr-managers", [Everyone])])
    ];

    public static IReadOnlyList<Group> Groups => [.. Grants.Select(grant => new Group(grant.GroupId, grant.GroupName, ProductId, grant.OrganizationId))];

    public static IReadOnlyList<GroupMembership> GroupMemberships =>
        [.. Grants.SelectMany(grant => grant.Members.Select(user => new GroupMembership(MembershipId(user, grant.OrganizationId), grant.GroupId)))];

    public static IReadOnlyList<Assignment> Assignments =>
        [.. Grants.SelectMany(grant => grant.Assignments.Select(a => new Assignment(a.AssignmentId, grant.OrganizationId, grant.GroupId, a.RoleId)))];

    public static IReadOnlyList<AssignmentScope> AssignmentScopes =>
        [.. Grants.SelectMany(grant => grant.Assignments.SelectMany(a => a.Scopes.Select((scope, index) =>
            new AssignmentScope($"scope-{a.AssignmentId["assignment-".Length..]}-{index + 1}", a.AssignmentId, scope.Kind, scope.Value))))];

    public static AccessConfigurationTables Tables => new()
    {
        OrganizationProducts = OrganizationProducts,
        OrganizationProductBrands = OrganizationProductBrands,
        Roles = Roles,
        RolePermissions = RolePermissions,
        Groups = Groups,
        GroupMemberships = GroupMemberships,
        Assignments = Assignments,
        AssignmentScopes = AssignmentScopes,
        Departments = Departments,
        Employees = Employees,
        DirectoryGroups = DirectoryGroups,
        DirectoryGroupMembers = DirectoryGroupMembers
    };
}
