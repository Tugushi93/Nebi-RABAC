using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.UnitTests.Builders;
using Nebi.Authorization.UnitTests.Engine;
using static Nebi.Authorization.UnitTests.Builders.Scenarios;

namespace Nebi.Authorization.UnitTests.Matrix;

/// <summary>
/// <c>hr.report.read</c>: Person-scoped in the catalogue (confirmed against
/// <c>HrPermissionCatalog</c> and the HR seed), so a report is read over exactly the people the
/// carrying assignment reaches. The reporting reach is answered by <c>resolve-scope</c>; whether
/// one person is inside it, by <c>decide</c>. No report is generated and nothing is filtered here.
/// </summary>
/// <remarks>
/// Built on <see cref="Scenarios.Hierarchy"/> (Headquarters → Finance {Accounting, Payroll},
/// Engineering {Backend, Frontend}, Sales {Domestic, International}; one employee per unit; a unit
/// group and a subtree group per unit) with a reporting role added.
/// </remarks>
public class HrReportScopeTests
{
    private const string ReportRead = "hr.report.read";
    private const string ReportRole = "role-h-reporter";
    private const string ReportGroup = "grp-h-reporters";
    private const string Reporter = "reporter";

    private static AccessConfigurationBuilder Data() => Hierarchy()
        .Permission(ReportRead, Hr, Nebi.AccessManagement.MockData.Domain.Entities.ScopeDimension.Person)
        .User(Reporter).Member(Reporter, OrgH)
        .Role(ReportRole, OrgH, Hr, ReportRead)
        .Group(ReportGroup, OrgH, Hr, Reporter);

    private static ScopeResolutionResult Reach(IAuthorizationDecisionService engine, string user = Reporter)
        => engine.ResolveScope(new ScopeResolutionInput { UserId = user, OrganizationId = OrgH, ProductId = Hr, PermissionKey = ReportRead });

    [Fact]
    public void The_catalogue_dimension_is_Person_and_the_report_is_decided_per_person()
    {
        var engine = TestEngine.Create();
        // The shipped seed: hr.report.read is a Person key, so asked without a target it is target_missing, never a bulk allow.
        Assert.Equal(DecisionReasonCodes.TargetMissing, engine.Decide("user-nino", "org-a", "hr", ReportRead).Reason);
        Assert.True(engine.Person("user-nino", "org-a", "hr", ReportRead, "emp-a-finance-1").Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person("user-nino", "org-a", "hr", ReportRead, "emp-a-it-1").Reason);
    }

    [Fact]
    public void The_Finance_manager_receives_the_Finance_reporting_scope()
    {
        var engine = Data().Assign("asg-report", ReportGroup, ReportRole, GroupRow(Subtree("finance"))).Engine();

        var reach = Reach(engine);
        Assert.Equal(ResolvedScopeKinds.Restricted, reach.Scope!.Kind);
        Assert.Equal([Subtree("finance")], reach.Scope.DirectoryGroupIds);
        Assert.True(engine.Person(Reporter, OrgH, Hr, ReportRead, EmployeeOf("payroll")).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Reporter, OrgH, Hr, ReportRead, EmployeeOf("backend")).Reason);
    }

    [Fact]
    public void The_Engineering_manager_receives_the_Engineering_scope()
    {
        var engine = Data().Assign("asg-report", ReportGroup, ReportRole, GroupRow(Subtree("engineering"))).Engine();

        Assert.Equal([Subtree("engineering")], Reach(engine).Scope!.DirectoryGroupIds);
        Assert.True(engine.Person(Reporter, OrgH, Hr, ReportRead, EmployeeOf("frontend")).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Reporter, OrgH, Hr, ReportRead, EmployeeOf("accounting")).Reason);
    }

    [Fact]
    public void Several_unit_assignments_aggregate_and_are_all_named()
    {
        var engine = Data()
            .Assign("asg-report-finance", ReportGroup, ReportRole, GroupRow(Unit("finance")))
            .Group("grp-h-reporters-2", OrgH, Hr, Reporter)
            .Assign("asg-report-sales", "grp-h-reporters-2", ReportRole, GroupRow(Subtree("sales")))
            .Engine();

        var reach = Reach(engine);
        Assert.Equal([Unit("finance"), Subtree("sales")], reach.Scope!.DirectoryGroupIds);
        Assert.Equal(["asg-report-finance", "asg-report-sales"], reach.Via);
        Assert.True(engine.Person(Reporter, OrgH, Hr, ReportRead, EmployeeOf("international")).Allowed);
        Assert.True(engine.Person(Reporter, OrgH, Hr, ReportRead, EmployeeOf("finance")).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Reporter, OrgH, Hr, ReportRead, EmployeeOf("accounting")).Reason);
    }

    [Fact]
    public void Explicit_employee_rows_return_exactly_the_selected_employees()
    {
        var engine = Data().Assign("asg-report", ReportGroup, ReportRole, PersonRow(EmployeeOf("payroll")), PersonRow(EmployeeOf("frontend"))).Engine();

        var reach = Reach(engine);
        Assert.Equal([EmployeeOf("frontend"), EmployeeOf("payroll")], reach.Scope!.PersonIds);
        Assert.True(engine.Person(Reporter, OrgH, Hr, ReportRead, EmployeeOf("frontend")).Allowed);
        Assert.True(engine.Person(Reporter, OrgH, Hr, ReportRead, EmployeeOf("payroll")).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Reporter, OrgH, Hr, ReportRead, EmployeeOf("accounting")).Reason);
    }

    [Fact]
    public void A_direct_unit_scope_excludes_descendants_and_a_subtree_scope_includes_them()
    {
        var direct = Data().Assign("asg-report", ReportGroup, ReportRole, GroupRow(Unit("finance"))).Engine();
        Assert.True(direct.Person(Reporter, OrgH, Hr, ReportRead, EmployeeOf("finance")).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, direct.Person(Reporter, OrgH, Hr, ReportRead, EmployeeOf("accounting")).Reason);

        var subtree = Data().Assign("asg-report", ReportGroup, ReportRole, GroupRow(Subtree("finance"))).Engine();
        Assert.True(subtree.Person(Reporter, OrgH, Hr, ReportRead, EmployeeOf("finance")).Allowed);
        Assert.True(subtree.Person(Reporter, OrgH, Hr, ReportRead, EmployeeOf("accounting")).Allowed);
        Assert.True(subtree.Person(Reporter, OrgH, Hr, ReportRead, EmployeeOf("payroll")).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, subtree.Person(Reporter, OrgH, Hr, ReportRead, EmployeeOf("backend")).Reason);
    }

    [Fact]
    public void Everyone_requires_an_explicit_row_and_is_never_implied_by_many_units()
    {
        var everyUnit = Data().Assign("asg-report", ReportGroup, ReportRole, [.. Units.Keys.Select(unit => GroupRow(Unit(unit)))]).Engine();
        var reach = Reach(everyUnit);
        Assert.Equal(ResolvedScopeKinds.Restricted, reach.Scope!.Kind);
        Assert.False(reach.Scope.EveryoneInOrganization);

        var everyone = Data().Assign("asg-report", ReportGroup, ReportRole, Everyone).Engine();
        Assert.Equal(ResolvedScopeKinds.Unrestricted, Reach(everyone).Scope!.Kind);
        Assert.True(everyone.Person(Reporter, OrgH, Hr, ReportRead, EmployeeOf("headquarters")).Allowed);
    }

    [Fact]
    public void A_scope_without_the_report_permission_grants_nothing()
    {
        var engine = Data()
            .Role("role-h-no-report", OrgH, Hr, EmployeeList)
            .Assign("asg-no-report", ReportGroup, "role-h-no-report", GroupRow(Subtree("finance")))
            .Engine();

        Assert.Equal(DecisionReasonCodes.NoGrant, Reach(engine).Reason);
        Assert.Equal(DecisionReasonCodes.NoGrant, engine.Person(Reporter, OrgH, Hr, ReportRead, EmployeeOf("payroll")).Reason);
    }

    [Fact]
    public void The_report_permission_without_a_scope_grants_nothing()
    {
        var engine = Data().Assign("asg-report", ReportGroup, ReportRole).Engine();

        var reach = Reach(engine);
        Assert.False(reach.Allowed);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, reach.Reason);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, engine.Person(Reporter, OrgH, Hr, ReportRead, EmployeeOf("payroll")).Reason);
    }

    [Fact]
    public void A_disabled_account_membership_or_product_follows_the_existing_context_policy()
    {
        Assert.Equal(DecisionReasonCodes.UserDisabled, Reach(Data().Assign("asg-report", ReportGroup, ReportRole, Everyone).SetUserStatus(Reporter, active: false).Engine()).Reason);
        Assert.Equal(DecisionReasonCodes.OrganizationNotAMember, Reach(Data().Assign("asg-report", ReportGroup, ReportRole, Everyone).SetMembership(Reporter, OrgH, active: false).Engine()).Reason);
        Assert.Equal(DecisionReasonCodes.ProductNotEnabledForOrganization, Reach(Data().Assign("asg-report", ReportGroup, ReportRole, Everyone).SetEnablement(OrgH, Hr, active: false).Engine()).Reason);
    }

    [Fact]
    public void Another_organizations_employees_are_excluded_even_under_Everyone()
    {
        var engine = Data()
            .Department("dept-b", OrgB).Employee("emp-b-1", OrgB, "dept-b")
            .Assign("asg-report", ReportGroup, ReportRole, Everyone)
            .Engine();

        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Reporter, OrgH, Hr, ReportRead, "emp-b-1").Reason);
    }

    [Fact]
    public void Scope_and_permission_removal_take_effect_on_the_next_read()
    {
        var builder = Data().Assign("asg-report", ReportGroup, ReportRole, GroupRow(Subtree("finance")));
        Assert.True(Reach(builder.Engine()).Allowed);

        builder.RemoveScopes("asg-report");
        Assert.Equal(DecisionReasonCodes.NoScopeRow, Reach(builder.Engine()).Reason);

        builder.Scope("asg-report", ScopeKind.DirectoryGroup, Subtree("finance")).RemoveRolePermission(ReportRole, ReportRead);
        Assert.Equal(DecisionReasonCodes.NoGrant, Reach(builder.Engine()).Reason);
    }

    [Fact]
    public void Everything_the_reach_names_is_allowed_and_everything_else_is_not()
    {
        var engine = Data().Assign("asg-report", ReportGroup, ReportRole, GroupRow(Subtree("engineering")), PersonRow(EmployeeOf("domestic"))).Engine();
        var reach = Reach(engine).Scope!;

        foreach (var unit in Units.Keys)
        {
            var inside = Descendants("engineering").Contains(unit) || unit == "domestic";
            Assert.Equal(inside, engine.Person(Reporter, OrgH, Hr, ReportRead, EmployeeOf(unit)).Allowed);
        }

        Assert.Equal([Subtree("engineering")], reach.DirectoryGroupIds);
        Assert.Equal([EmployeeOf("domestic")], reach.PersonIds);
    }
}
