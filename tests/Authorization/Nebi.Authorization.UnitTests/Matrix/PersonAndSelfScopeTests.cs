using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.UnitTests.Builders;
using static Nebi.Authorization.UnitTests.Builders.Scenarios;

namespace Nebi.Authorization.UnitTests.Matrix;

/// <summary>
/// The Person and Self scope kinds: a reach that names one employee, and a reach that names the
/// caller's own record.
/// </summary>
public class PersonAndSelfScopeTests
{
    // ---- Person: the manager updates Employee A only -------------------------------------------------

    private static AccessConfigurationBuilder PersonScopedUpdate(params string[] employees)
    {
        var builder = HrScenario().Assign("asg-update", "grp-a-managers", "role-a-updater");

        foreach (var employee in employees)
        {
            builder.Scope("asg-update", Nebi.Authorization.Features.Decide.ScopeKind.Person, employee);
        }

        return builder;
    }

    [Theory]
    [InlineData(Finance1, true)]
    [InlineData(Finance2, false)]
    [InlineData(Eng1, false)]
    public void A_person_row_reaches_the_named_employee_and_no_other(string employee, bool allowed)
    {
        var result = PersonScopedUpdate(Finance1).Engine().Person(Manager, OrgA, Hr, EmployeeUpdate, employee);

        Assert.Equal(allowed, result.Allowed);
        Assert.Equal(allowed ? DecisionReasonCodes.Allowed : DecisionReasonCodes.TargetOutsideScope, result.Reason);
        Assert.Equal(["asg-update"], result.Via);
    }

    [Fact]
    public void An_employee_of_another_organization_is_outside_every_reach()
    {
        var result = PersonScopedUpdate(Finance1).Engine().Person(Manager, OrgA, Hr, EmployeeUpdate, FinanceB);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    [Fact]
    public void An_unknown_employee_is_a_missing_target()
    {
        var result = PersonScopedUpdate(Finance1).Engine().Person(Manager, OrgA, Hr, EmployeeUpdate, "emp-nobody");

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetMissing, result.Reason);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_missing_employee_identifier_is_a_missing_target(string? targetId)
    {
        var result = PersonScopedUpdate(Finance1).Engine().Decide(Manager, OrgA, Hr, EmployeeUpdate, "Person", targetId);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetMissing, result.Reason);
    }

    [Fact]
    public void Several_explicitly_named_employees_are_each_in_reach_and_nobody_else_is()
    {
        var engine = PersonScopedUpdate(Finance1, Eng1).Engine();

        Assert.True(engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Allowed);
        Assert.True(engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Eng1).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance2).Reason);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Sales1).Reason);
    }

    [Fact]
    public void Removing_one_employee_from_the_reach_removes_only_that_employee()
    {
        var engine = PersonScopedUpdate(Finance1, Eng1)
            .RemoveScope("asg-update", Nebi.Authorization.Features.Decide.ScopeKind.Person, Eng1)
            .Engine();

        Assert.True(engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Eng1).Reason);
    }

    [Fact]
    public void Adding_another_employee_to_the_reach_adds_only_that_employee()
    {
        var engine = PersonScopedUpdate(Finance1)
            .Scope("asg-update", Nebi.Authorization.Features.Decide.ScopeKind.Person, Sales1)
            .Engine();

        Assert.True(engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Allowed);
        Assert.True(engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Sales1).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance2).Reason);
    }

    [Theory]
    [InlineData("Brand")]
    [InlineData("Customer")]
    [InlineData("person ")]
    public void A_valid_employee_identifier_under_the_wrong_target_type_is_a_missing_target(string targetType)
    {
        // The proxy sends the dimension it read from the manifest. A Person permission with a
        // target typed as something else was not given the target it needs.
        var result = PersonScopedUpdate(Finance1).Engine().Decide(Manager, OrgA, Hr, EmployeeUpdate, targetType, Finance1);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetMissing, result.Reason);
    }

    [Theory]
    [InlineData("Person")]
    [InlineData("person")]
    [InlineData("PERSON")]
    [InlineData(null)]
    public void The_target_type_is_optional_and_case_insensitive(string? targetType)
        => Assert.True(PersonScopedUpdate(Finance1).Engine().Decide(Manager, OrgA, Hr, EmployeeUpdate, targetType, Finance1).Allowed);

    [Fact]
    public void An_existing_employee_outside_the_configured_reach_is_denied_not_missing()
    {
        var result = PersonScopedUpdate(Finance1).Engine().Person(Manager, OrgA, Hr, EmployeeUpdate, Finance2);

        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    [Fact]
    public void Employee_status_is_not_part_of_the_model_so_a_reach_is_decided_by_membership_alone()
    {
        // The Employee record carries no status. A person named by the reach is in reach as long
        // as the record exists; an employee who leaves is removed by the directory, which is a
        // missing target. This states the contract rather than inventing a status.
        var builder = PersonScopedUpdate(Finance1);
        Assert.True(builder.Engine().Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Allowed);

        var tables = builder.Build();
        var gone = Engine.TestEngine.Create(tables with
        {
            Employees = [.. tables.Employees.Where(employee => employee.EmployeeId != Finance1)],
            DirectoryGroupMembers = [.. tables.DirectoryGroupMembers.Where(member => member.EmployeeId != Finance1)],
            AssignmentScopes = [.. tables.AssignmentScopes.Where(scope => scope.Value != Finance1)]
        });

        Assert.Equal(DecisionReasonCodes.TargetMissing, gone.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Reason);
    }

    // ---- Self: the caller's own record ----------------------------------------------------------------------

    private static AccessConfigurationBuilder SelfScopedRead() => HrScenario()
        .Assign("asg-self", "grp-a-self", "role-a-reader", SelfRow);

    [Fact]
    public void Self_reaches_the_callers_own_record()
    {
        var result = SelfScopedRead().Engine().Person(Self, OrgA, Hr, EmployeeRead, SelfRecord);

        Assert.True(result.Allowed);
        Assert.Equal(["asg-self"], result.Via);
    }

    [Theory]
    [InlineData(Finance1)]
    [InlineData(Eng1)]
    public void Self_reaches_no_other_record_even_in_the_callers_own_unit(string employee)
    {
        // Eng1 shares the Engineering unit with the caller's record. Self is not a unit.
        var result = SelfScopedRead().Engine().Person(Self, OrgA, Hr, EmployeeRead, employee);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    [Fact]
    public void A_caller_with_no_employee_record_reaches_nobody_through_Self()
    {
        // The manager holds the self-scoped role but no employee record is linked to them.
        var result = SelfScopedRead().GroupMember("grp-a-self", Manager).Engine().Person(Manager, OrgA, Hr, EmployeeRead, SelfRecord);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    [Fact]
    public void Self_is_decided_by_the_user_linked_to_the_employee_record_not_by_matching_identifiers()
    {
        // An employee whose identifier equals the caller's user id, but is linked to somebody
        // else. Only the authoritative link counts.
        var result = SelfScopedRead()
            .Employee(Self, OrgA, "dept-a-sales", userId: Manager)
            .Engine().Person(Self, OrgA, Hr, EmployeeRead, Self);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    [Fact]
    public void A_record_of_the_caller_in_another_organization_is_outside_this_organizations_reach()
    {
        // The caller also belongs to org-b, where a second record is linked to them. A Self row of
        // the org-a assignment does not reach it: the target is org-b's.
        var result = SelfScopedRead()
            .Member(Self, OrgB)
            .Employee("emp-b-self", OrgB, "dept-b-finance", userId: Self)
            .Engine().Person(Self, OrgA, Hr, EmployeeRead, "emp-b-self");

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    [Theory]
    [InlineData(null, DecisionReasonCodes.TargetMissing)]
    [InlineData("emp-nobody", DecisionReasonCodes.TargetMissing)]
    public void Self_needs_a_resolvable_target_like_every_other_reach(string? target, string reason)
        => Assert.Equal(reason, SelfScopedRead().Engine().Decide(Self, OrgA, Hr, EmployeeRead, "Person", target).Reason);

    [Fact]
    public void Self_combined_with_another_reach_on_the_same_assignment_adds_up()
    {
        var engine = SelfScopedRead()
            .Scope("asg-self", Nebi.Authorization.Features.Decide.ScopeKind.DirectoryGroup, DgFinance)
            .Engine();

        Assert.True(engine.Person(Self, OrgA, Hr, EmployeeRead, SelfRecord).Allowed);
        Assert.True(engine.Person(Self, OrgA, Hr, EmployeeRead, Finance1).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Self, OrgA, Hr, EmployeeRead, Eng1).Reason);
    }

    [Fact]
    public void Self_grants_nothing_for_permissions_the_assignment_does_not_carry()
    {
        var result = SelfScopedRead().Engine().Person(Self, OrgA, Hr, EmployeeUpdate, SelfRecord);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, result.Reason);
    }

    [Fact]
    public void Self_does_not_need_a_target_for_an_unscoped_permission_of_the_same_role()
    {
        var engine = SelfScopedRead().RolePermission("role-a-reader", EmployeeList).Engine();

        Assert.True(engine.Decide(Self, OrgA, Hr, EmployeeList).Allowed);
    }
}
