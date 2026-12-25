using Nebi.Authorization.Features.Decide;
using AmEntities = Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.Authorization.UnitTests.Builders;

/// <summary>
/// The controlled starting points the matrix tests build on. Every identifier is synthetic, so
/// nothing here depends on the development seed.
/// </summary>
internal static class Scenarios
{
    // ---- Standard RBAC: two organizations, two products, three people ----------------------------

    public const string OrgA = "org-a";
    public const string OrgB = "org-b";
    public const string Alice = "alice";   // member of org-a only
    public const string Bob = "bob";       // member of org-a and org-b
    public const string Carol = "carol";   // member of org-b only
    public const string Crm = "crm";
    public const string Chat = "chat";
    public const string CrmRead = "crm.customer.read";
    public const string CrmUpdate = "crm.customer.update";
    public const string ChatSend = "chat.message.send";

    /// <summary>
    /// Alice reads CRM customers in org-a through one group and one role. Carol does the same in
    /// org-b. Bob belongs to both organizations and holds nothing anywhere yet.
    /// </summary>
    public static AccessConfigurationBuilder Standard() => new AccessConfigurationBuilder()
        .Organization(OrgA)
        .Organization(OrgB)
        .User(Alice).Member(Alice, OrgA)
        .User(Bob).Member(Bob, OrgA).Member(Bob, OrgB)
        .User(Carol).Member(Carol, OrgB)
        .Product(Crm).Enable(OrgA, Crm).Enable(OrgB, Crm)
        .Product(Chat).Enable(OrgA, Chat)
        .Permission(CrmRead, Crm)
        .Permission(CrmUpdate, Crm)
        .Permission(ChatSend, Chat)
        .Role("role-a-reader", OrgA, Crm, CrmRead)
        .Role("role-a-editor", OrgA, Crm, CrmRead, CrmUpdate)
        .Role("role-a-chat", OrgA, Chat, ChatSend)
        .Role("role-b-reader", OrgB, Crm, CrmRead)
        .Group("grp-a-readers", OrgA, Crm, Alice)
        .Group("grp-a-editors", OrgA, Crm)
        .Group("grp-a-chat", OrgA, Chat)
        .Group("grp-b-readers", OrgB, Crm, Carol)
        .Assign("asg-a-readers", "grp-a-readers", "role-a-reader")
        .Assign("asg-b-readers", "grp-b-readers", "role-b-reader");

    // ---- Scoped RBAC: an HR-shaped product with people, units and brands ---------------------------

    public const string Hr = "hr";
    public const string EmployeeUpdate = "hr.employee.update";   // Person
    public const string EmployeeRead = "hr.employee.read";       // Person
    public const string EmployeeList = "hr.employee.list";       // Person: a collection, narrowed by resolve-scope
    public const string ProfileRead = "hr.profile.read";         // None: the one genuinely unscoped HR key
    public const string BrandReportRead = "hr.brand-report.read"; // Brand
    public const string Manager = "manager";   // org-a, holds whatever the test assigns
    public const string Self = "self";         // org-a, linked to emp-a-self
    public const string Outsider = "outsider"; // org-b
    public const string Finance1 = "emp-a-finance-1";
    public const string Finance2 = "emp-a-finance-2";
    public const string Eng1 = "emp-a-eng-1";
    public const string Sales1 = "emp-a-sales-1";
    public const string SelfRecord = "emp-a-self";
    public const string FinanceB = "emp-b-finance-1";
    public const string DgFinance = "dg-a-finance";
    public const string DgEngineering = "dg-a-engineering";
    public const string DgSales = "dg-a-sales";
    public const string DgEmpty = "dg-a-empty";
    public const string DgFinanceB = "dg-b-finance";
    public const string BrandA1 = "brand-a-1";
    public const string BrandA2 = "brand-a-2";
    public const string BrandB1 = "brand-b-1";

    /// <summary>
    /// The HR product in org-a and org-b with people in Finance, Engineering and Sales, prepared
    /// directory groups for each, and two brands. The manager is in <c>grp-a-managers</c>, which
    /// holds nothing until a test assigns a role to it.
    /// </summary>
    public static AccessConfigurationBuilder HrScenario() => new AccessConfigurationBuilder()
        .Organization(OrgA)
        .Organization(OrgB)
        .User(Manager).Member(Manager, OrgA)
        .User(Self).Member(Self, OrgA)
        .User(Outsider).Member(Outsider, OrgB)
        .Product(Hr, mode: AmEntities.AuthorizationMode.ScopedRbac).Enable(OrgA, Hr).Enable(OrgB, Hr)
        .Permission(EmployeeUpdate, Hr, AmEntities.ScopeDimension.Person)
        .Permission(EmployeeRead, Hr, AmEntities.ScopeDimension.Person)
        .Permission(EmployeeList, Hr, AmEntities.ScopeDimension.Person)
        .Permission(ProfileRead, Hr)
        .Permission(BrandReportRead, Hr, AmEntities.ScopeDimension.Brand)
        .Department("dept-a-finance", OrgA)
        .Department("dept-a-engineering", OrgA)
        .Department("dept-a-sales", OrgA)
        .Department("dept-b-finance", OrgB)
        .Employee(Finance1, OrgA, "dept-a-finance")
        .Employee(Finance2, OrgA, "dept-a-finance")
        .Employee(Eng1, OrgA, "dept-a-engineering")
        .Employee(Sales1, OrgA, "dept-a-sales")
        .Employee(SelfRecord, OrgA, "dept-a-engineering", Self)
        .Employee(FinanceB, OrgB, "dept-b-finance")
        .DirectoryGroup(DgFinance, OrgA, AmEntities.DirectoryGroupKind.OrganizationalUnit, Finance1, Finance2)
        .DirectoryGroup(DgEngineering, OrgA, AmEntities.DirectoryGroupKind.OrganizationalUnit, Eng1, SelfRecord)
        .DirectoryGroup(DgSales, OrgA, AmEntities.DirectoryGroupKind.OrganizationalUnit, Sales1)
        .DirectoryGroup(DgEmpty, OrgA, AmEntities.DirectoryGroupKind.Group)
        .DirectoryGroup(DgFinanceB, OrgB, AmEntities.DirectoryGroupKind.OrganizationalUnit, FinanceB)
        .Brand(BrandA1, OrgA, Hr)
        .Brand(BrandA2, OrgA, Hr)
        .Brand(BrandB1, OrgB, Hr)
        .Role("role-a-updater", OrgA, Hr, EmployeeUpdate)
        .Role("role-a-reader", OrgA, Hr, EmployeeRead)
        .Role("role-a-manager", OrgA, Hr, EmployeeUpdate, EmployeeRead, EmployeeList, ProfileRead)
        .Role("role-a-brand", OrgA, Hr, BrandReportRead)
        .Role("role-b-manager", OrgB, Hr, EmployeeUpdate, EmployeeRead, EmployeeList, ProfileRead)
        .Group("grp-a-managers", OrgA, Hr, Manager)
        .Group("grp-a-self", OrgA, Hr, Self)
        .Group("grp-b-managers", OrgB, Hr, Outsider);

    // ---- a controlled organizational hierarchy ----------------------------------------------------

    public const string OrgH = "org-h";
    public const string HrAdmin = "hr-admin";
    public const string HierarchyGroup = "grp-h-admins";
    public const string UpdaterRole = "role-h-updater";

    /// <summary>
    /// Headquarters → Finance {Accounting, Payroll}, Engineering {Backend, Frontend},
    /// Sales {Domestic, International}, one employee per unit.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string?> Units = new Dictionary<string, string?>
    {
        ["headquarters"] = null,
        ["finance"] = "headquarters",
        ["accounting"] = "finance",
        ["payroll"] = "finance",
        ["engineering"] = "headquarters",
        ["backend"] = "engineering",
        ["frontend"] = "engineering",
        ["sales"] = "headquarters",
        ["domestic"] = "sales",
        ["international"] = "sales"
    };

    public static string EmployeeOf(string unit) => $"emp-{unit}";

    /// <summary>The prepared group holding exactly the unit's own people.</summary>
    public static string Unit(string unit) => $"dg-{unit}";

    /// <summary>The prepared group holding the unit and everything beneath it.</summary>
    public static string Subtree(string unit) => $"dg-{unit}-tree";

    /// <summary>
    /// The hierarchy as the directory would publish it: one group per unit, and one per subtree.
    /// </summary>
    /// <remarks>
    /// The subtree expansion is computed here, in the test, because expanding a hierarchy is the
    /// directory's job and not the engine's. The engine only ever asks whether an employee is in a
    /// named group; these tests check that it asks the right group and believes the answer.
    /// </remarks>
    public static AccessConfigurationBuilder Hierarchy()
    {
        var builder = new AccessConfigurationBuilder()
            .Organization(OrgH)
            .Organization(OrgB)
            .User(HrAdmin).Member(HrAdmin, OrgH)
            .Product(Hr, mode: AmEntities.AuthorizationMode.ScopedRbac).Enable(OrgH, Hr)
            .Permission(EmployeeUpdate, Hr, AmEntities.ScopeDimension.Person)
            .Permission(EmployeeList, Hr, AmEntities.ScopeDimension.Person)
            .Role(UpdaterRole, OrgH, Hr, EmployeeUpdate, EmployeeList)
            .Group(HierarchyGroup, OrgH, Hr, HrAdmin);

        foreach (var unit in Units.Keys)
        {
            builder.Department($"dept-{unit}", OrgH).Employee(EmployeeOf(unit), OrgH, $"dept-{unit}");
        }

        foreach (var unit in Units.Keys)
        {
            builder.DirectoryGroup(Unit(unit), OrgH, AmEntities.DirectoryGroupKind.OrganizationalUnit, EmployeeOf(unit));
            builder.DirectoryGroup(Subtree(unit), OrgH, AmEntities.DirectoryGroupKind.OrganizationalUnit, [.. Descendants(unit).Select(EmployeeOf)]);
        }

        return builder;
    }

    /// <summary>The unit and every unit beneath it.</summary>
    public static IEnumerable<string> Descendants(string unit)
        => Units.Keys.Where(candidate => IsOrBelow(candidate, unit));

    private static bool IsOrBelow(string candidate, string ancestor)
    {
        for (var current = candidate; current is not null; current = Units[current])
        {
            if (current == ancestor)
            {
                return true;
            }
        }

        return false;
    }

    // ---- brand-scoped products that exist only here -----------------------------------------------

    public const string EgoFi = "egofi";
    public const string Tikito = "tikito";
    public const string Unbox = "unbox";
    public const string EgoFiRead = "egofi.customer.read";
    public const string EgoFiUpdate = "egofi.customer.update";
    public const string TikitoRead = "tikito.customer.read";
    public const string TikitoUpdate = "tikito.customer.update";
    public const string UnboxRead = "unbox.order.read";
    public const string Merchant = "merchant";
    public const string Brand1 = "brand-1";
    public const string Brand2 = "brand-2";
    public const string Brand3 = "brand-3";

    /// <summary>
    /// Three Brand-scoped products the engine has never heard of by name, in org-a with three
    /// brands. The merchant is in one group per product; each group holds nothing until a test
    /// assigns a role to it.
    /// </summary>
    public static AccessConfigurationBuilder Brands() => new AccessConfigurationBuilder()
        .Organization(OrgA)
        .Organization(OrgB)
        .User(Merchant).Member(Merchant, OrgA).Member(Merchant, OrgB)
        .Product(EgoFi, mode: AmEntities.AuthorizationMode.ScopedRbac).Enable(OrgA, EgoFi)
        .Product(Tikito, mode: AmEntities.AuthorizationMode.ScopedRbac).Enable(OrgA, Tikito).Enable(OrgB, Tikito)
        .Product(Unbox, mode: AmEntities.AuthorizationMode.ScopedRbac).Enable(OrgA, Unbox)
        .Permission(EgoFiRead, EgoFi, AmEntities.ScopeDimension.Brand)
        .Permission(EgoFiUpdate, EgoFi, AmEntities.ScopeDimension.Brand)
        .Permission(TikitoRead, Tikito, AmEntities.ScopeDimension.Brand)
        .Permission(TikitoUpdate, Tikito, AmEntities.ScopeDimension.Brand)
        .Permission(UnboxRead, Unbox, AmEntities.ScopeDimension.Brand)
        .Brand(Brand1, OrgA, EgoFi, Tikito, Unbox)
        .Brand(Brand2, OrgA, EgoFi, Tikito, Unbox)
        .Brand(Brand3, OrgA, EgoFi, Tikito, Unbox)
        .Brand(BrandB1, OrgB, Tikito)
        .Role("role-a-egofi-reader", OrgA, EgoFi, EgoFiRead)
        .Role("role-a-egofi-editor", OrgA, EgoFi, EgoFiRead, EgoFiUpdate)
        .Role("role-a-tikito-reader", OrgA, Tikito, TikitoRead)
        .Role("role-a-tikito-editor", OrgA, Tikito, TikitoRead, TikitoUpdate)
        .Role("role-a-unbox-reader", OrgA, Unbox, UnboxRead)
        .Role("role-b-tikito-reader", OrgB, Tikito, TikitoRead)
        .Group("grp-a-egofi", OrgA, EgoFi, Merchant)
        .Group("grp-a-egofi-2", OrgA, EgoFi, Merchant)
        .Group("grp-a-tikito", OrgA, Tikito, Merchant)
        .Group("grp-a-unbox", OrgA, Unbox, Merchant)
        .Group("grp-b-tikito", OrgB, Tikito, Merchant);

    public static (ScopeKind Kind, string? Value) BrandRow(string brandId) => (ScopeKind.Brand, brandId);

    public static (ScopeKind Kind, string? Value) AllBrands => (ScopeKind.AllBrandsOfOrganization, null);

    public static (ScopeKind Kind, string? Value) PersonRow(string employeeId) => (ScopeKind.Person, employeeId);

    public static (ScopeKind Kind, string? Value) GroupRow(string directoryGroupId) => (ScopeKind.DirectoryGroup, directoryGroupId);

    public static (ScopeKind Kind, string? Value) Everyone => (ScopeKind.EveryoneInOrganization, null);

    public static (ScopeKind Kind, string? Value) SelfRow => (ScopeKind.Self, null);
}
