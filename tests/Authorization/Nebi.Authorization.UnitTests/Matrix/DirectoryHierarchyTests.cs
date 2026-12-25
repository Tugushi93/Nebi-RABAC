using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.UnitTests.Builders;
using static Nebi.Authorization.UnitTests.Builders.Scenarios;

namespace Nebi.Authorization.UnitTests.Matrix;

/// <summary>
/// Organizational structure over a controlled hierarchy, and the EveryoneInOrganization reach.
/// </summary>
/// <remarks>
/// <para>
/// Headquarters → Finance {Accounting, Payroll}, Engineering {Backend, Frontend},
/// Sales {Domestic, International}. The directory publishes two prepared groups per unit: the
/// unit alone and the unit with everything beneath it. The engine never walks the tree; it asks
/// whether the target is in the named group. These tests therefore prove two things: that a
/// direct-unit reach stops at the unit, and that a subtree reach goes exactly as far as the
/// directory expanded it — and nothing about how the directory expands, which is its own job.
/// </para>
/// </remarks>
public class DirectoryHierarchyTests
{
    private static IAuthorizationDecisionService Reaching(params string[] directoryGroups)
    {
        var builder = Hierarchy().Assign("asg-h", HierarchyGroup, UpdaterRole);

        foreach (var group in directoryGroups)
        {
            builder.Scope("asg-h", ScopeKind.DirectoryGroup, group);
        }

        return builder.Engine();
    }

    private static AuthorizationDecisionResult Update(IAuthorizationDecisionService engine, string unit)
        => engine.Person(HrAdmin, OrgH, Hr, EmployeeUpdate, EmployeeOf(unit));

    // ---- a direct unit --------------------------------------------------------------------------------

    [Theory]
    [InlineData("finance", true)]
    [InlineData("accounting", false)]
    [InlineData("payroll", false)]
    [InlineData("engineering", false)]
    [InlineData("headquarters", false)]
    public void A_direct_unit_reach_stops_at_the_units_own_people(string unit, bool allowed)
    {
        var result = Update(Reaching(Unit("finance")), unit);

        Assert.Equal(allowed, result.Allowed);
        Assert.Equal(allowed ? DecisionReasonCodes.Allowed : DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    // ---- a unit with descendants ------------------------------------------------------------------------

    [Theory]
    [InlineData("finance", true)]
    [InlineData("accounting", true)]
    [InlineData("payroll", true)]
    [InlineData("engineering", false)]
    [InlineData("backend", false)]
    [InlineData("headquarters", false)]
    public void A_subtree_reach_goes_as_far_as_the_directory_expanded_it(string unit, bool allowed)
    {
        var result = Update(Reaching(Subtree("finance")), unit);

        Assert.Equal(allowed, result.Allowed);
        Assert.Equal(allowed ? DecisionReasonCodes.Allowed : DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    [Fact]
    public void The_root_subtree_reaches_every_unit_and_the_root_unit_reaches_only_itself()
    {
        var subtree = Reaching(Subtree("headquarters"));
        var unit = Reaching(Unit("headquarters"));

        Assert.All(Units.Keys, candidate => Assert.True(Update(subtree, candidate).Allowed));
        Assert.True(Update(unit, "headquarters").Allowed);
        Assert.All(Units.Keys.Where(candidate => candidate != "headquarters"), candidate => Assert.False(Update(unit, candidate).Allowed));
    }

    [Fact]
    public void A_leaf_unit_and_its_subtree_are_the_same_one_person()
    {
        var unit = Reaching(Unit("payroll"));
        var subtree = Reaching(Subtree("payroll"));

        foreach (var candidate in Units.Keys)
        {
            Assert.Equal(candidate == "payroll", Update(unit, candidate).Allowed);
            Assert.Equal(candidate == "payroll", Update(subtree, candidate).Allowed);
        }
    }

    [Fact]
    public void A_deep_reach_is_decided_by_group_membership_not_by_distance()
    {
        // Backend sits two levels under Headquarters. Its own unit group, the Engineering subtree
        // and the Headquarters subtree all contain it; the Finance subtree and Engineering's own
        // unit do not.
        Assert.True(Update(Reaching(Unit("backend")), "backend").Allowed);
        Assert.True(Update(Reaching(Subtree("engineering")), "backend").Allowed);
        Assert.True(Update(Reaching(Subtree("headquarters")), "backend").Allowed);
        Assert.False(Update(Reaching(Subtree("finance")), "backend").Allowed);
        Assert.False(Update(Reaching(Unit("engineering")), "backend").Allowed);
    }

    [Fact]
    public void Sibling_units_do_not_reach_each_other()
    {
        var engine = Reaching(Subtree("engineering"));

        Assert.True(Update(engine, "frontend").Allowed);
        Assert.False(Update(engine, "domestic").Allowed);
        Assert.False(Update(engine, "accounting").Allowed);
    }

    [Fact]
    public void Several_units_on_one_assignment_reach_their_union()
    {
        var engine = Reaching(Unit("accounting"), Unit("international"));

        Assert.True(Update(engine, "accounting").Allowed);
        Assert.True(Update(engine, "international").Allowed);
        Assert.False(Update(engine, "payroll").Allowed);
        Assert.False(Update(engine, "domestic").Allowed);
        Assert.False(Update(engine, "finance").Allowed);
    }

    [Fact]
    public void Overlapping_subtrees_reach_their_union_once()
    {
        var engine = Reaching(Subtree("finance"), Subtree("headquarters"));

        var result = Update(engine, "payroll");

        Assert.True(result.Allowed);
        Assert.Equal(["asg-h"], result.Via);
        Assert.True(Update(engine, "international").Allowed);
    }

    [Fact]
    public void An_employee_in_several_prepared_groups_is_reached_through_any_of_them()
    {
        // The directory also publishes an ad-hoc group holding one person from Finance and one from Sales.
        var engine = Hierarchy()
            .DirectoryGroup("dg-task-force", OrgH, Nebi.AccessManagement.MockData.Domain.Entities.DirectoryGroupKind.Group, EmployeeOf("payroll"), EmployeeOf("domestic"))
            .Assign("asg-h", HierarchyGroup, UpdaterRole, GroupRow("dg-task-force"))
            .Engine();

        Assert.True(Update(engine, "payroll").Allowed);
        Assert.True(Update(engine, "domestic").Allowed);
        Assert.False(Update(engine, "accounting").Allowed);
        Assert.False(Update(engine, "finance").Allowed);
    }

    [Fact]
    public void An_employee_outside_every_configured_group_is_denied()
    {
        var engine = Reaching(Unit("finance"), Unit("sales"));

        var result = Update(engine, "backend");

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    [Fact]
    public void An_empty_directory_group_reaches_nobody_and_is_not_no_scope_row()
    {
        var engine = Hierarchy()
            .DirectoryGroup("dg-empty", OrgH, Nebi.AccessManagement.MockData.Domain.Entities.DirectoryGroupKind.Group)
            .Assign("asg-h", HierarchyGroup, UpdaterRole, GroupRow("dg-empty"))
            .Engine();

        var result = Update(engine, "finance");

        Assert.False(result.Allowed);
        // A reach is configured; it simply contains nobody. That is outside-scope, not missing-scope.
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    [Fact]
    public void A_reach_naming_a_group_that_no_longer_exists_reaches_nobody()
    {
        // The store refuses a row pointing at a missing group, so the reachable state is the one
        // the directory leaves when it withdraws a group: the row is gone with it and the
        // permission has no reach. Never unrestricted access on a dangling reference.
        var builder = Hierarchy().Assign("asg-h", HierarchyGroup, UpdaterRole, GroupRow(Unit("finance")));
        var tables = builder.Build();

        var withdrawn = Engine.TestEngine.Create(tables with
        {
            DirectoryGroups = [.. tables.DirectoryGroups.Where(group => group.DirectoryGroupId != Unit("finance"))],
            DirectoryGroupMembers = [.. tables.DirectoryGroupMembers.Where(member => member.DirectoryGroupId != Unit("finance"))],
            AssignmentScopes = [.. tables.AssignmentScopes.Where(scope => scope.Value != Unit("finance"))]
        });

        var result = Update(withdrawn, "finance");

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, result.Reason);
    }

    [Fact]
    public void Moving_an_employee_between_units_moves_them_between_reaches_without_touching_the_assignment()
    {
        var builder = Hierarchy().Assign("asg-h", HierarchyGroup, UpdaterRole, GroupRow(Unit("finance")));
        Assert.False(Update(builder.Engine(), "backend").Allowed);

        // The directory moves the Backend person into Finance.
        builder.RemoveDirectoryGroupMember(Unit("backend"), EmployeeOf("backend")).DirectoryGroupMember(Unit("finance"), EmployeeOf("backend"));

        Assert.True(Update(builder.Engine(), "backend").Allowed);
        Assert.True(Update(builder.Engine(), "finance").Allowed);
    }

    [Fact]
    public void Removing_an_employee_from_the_group_removes_them_from_the_reach()
    {
        var builder = Hierarchy().Assign("asg-h", HierarchyGroup, UpdaterRole, GroupRow(Subtree("finance")));
        Assert.True(Update(builder.Engine(), "payroll").Allowed);

        builder.RemoveDirectoryGroupMember(Subtree("finance"), EmployeeOf("payroll"));

        Assert.False(Update(builder.Engine(), "payroll").Allowed);
        Assert.True(Update(builder.Engine(), "accounting").Allowed);
    }

    [Fact]
    public void A_unit_with_the_same_name_in_another_organization_is_not_this_organizations_unit()
    {
        // org-b has a Finance group too. The reach names org-h's; org-b's people are not in it,
        // and are in any case outside the organization.
        var engine = Hierarchy()
            .Department("dept-b-finance", OrgB).Employee("emp-b-finance", OrgB, "dept-b-finance")
            .DirectoryGroup("dg-b-finance", OrgB, Nebi.AccessManagement.MockData.Domain.Entities.DirectoryGroupKind.OrganizationalUnit, "emp-b-finance")
            .Assign("asg-h", HierarchyGroup, UpdaterRole, GroupRow(Unit("finance")))
            .Engine();

        var result = engine.Person(HrAdmin, OrgH, Hr, EmployeeUpdate, "emp-b-finance");

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    // ---- EveryoneInOrganization -------------------------------------------------------------------------------

    private static AccessConfigurationBuilder EveryoneUpdate() => HrScenario().Assign("asg-everyone", "grp-a-managers", "role-a-updater", Everyone);

    [Theory]
    [InlineData(Finance1)]
    [InlineData(Eng1)]
    [InlineData(Sales1)]
    [InlineData(SelfRecord)]
    public void Everyone_reaches_every_employee_of_the_organization(string employee)
    {
        var result = EveryoneUpdate().Engine().Person(Manager, OrgA, Hr, EmployeeUpdate, employee);

        Assert.True(result.Allowed);
        Assert.Equal(["asg-everyone"], result.Via);
    }

    [Fact]
    public void Everyone_does_not_reach_an_employee_of_another_organization()
    {
        var result = EveryoneUpdate().Engine().Person(Manager, OrgA, Hr, EmployeeUpdate, FinanceB);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    [Fact]
    public void Everyone_does_not_reach_across_even_when_the_caller_belongs_to_both_organizations()
    {
        // The manager also belongs to org-b. The org-a assignment's reach is org-a's people; asked
        // in org-b the assignment does not exist at all.
        var engine = EveryoneUpdate().Member(Manager, OrgB).Engine();

        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Manager, OrgA, Hr, EmployeeUpdate, FinanceB).Reason);
        Assert.Equal(DecisionReasonCodes.NoGrant, engine.Person(Manager, OrgB, Hr, EmployeeUpdate, FinanceB).Reason);
    }

    [Theory]
    [InlineData("emp-nobody", DecisionReasonCodes.TargetMissing)]
    [InlineData(null, DecisionReasonCodes.TargetMissing)]
    public void Everyone_still_needs_a_resolvable_target(string? target, string reason)
        => Assert.Equal(reason, EveryoneUpdate().Engine().Decide(Manager, OrgA, Hr, EmployeeUpdate, "Person", target).Reason);

    [Fact]
    public void Everyone_does_not_bypass_the_required_permission()
    {
        var result = EveryoneUpdate().Engine().Person(Manager, OrgA, Hr, EmployeeRead, Finance1);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, result.Reason);
    }

    [Fact]
    public void Everyone_does_not_bypass_a_switched_off_membership_organization_or_user()
    {
        var tables = EveryoneUpdate().Build();

        var membershipOff = Engine.TestEngine.Create(tables with
        {
            OrganizationMemberships = [.. tables.OrganizationMemberships.Select(membership =>
                membership.UserId == Manager ? membership with { Status = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus.Disabled } : membership)]
        });
        Assert.Equal(DecisionReasonCodes.OrganizationNotAMember, membershipOff.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Reason);

        var organizationOff = Engine.TestEngine.Create(tables with
        {
            Organizations = [.. tables.Organizations.Select(organization =>
                organization.OrganizationId == OrgA ? organization with { Status = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus.Disabled } : organization)]
        });
        Assert.Equal(DecisionReasonCodes.OrganizationDisabled, organizationOff.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Reason);

        var userOff = Engine.TestEngine.Create(tables with
        {
            Users = [.. tables.Users.Select(user =>
                user.UserId == Manager ? user with { Status = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus.Disabled } : user)]
        });
        Assert.Equal(DecisionReasonCodes.UserDisabled, userOff.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Reason);
    }

    [Fact]
    public void Everyone_is_revoked_with_the_permission_and_with_the_assignment()
    {
        var withoutPermission = EveryoneUpdate().RemoveRolePermission("role-a-updater", EmployeeUpdate).Engine();
        Assert.Equal(DecisionReasonCodes.NoGrant, withoutPermission.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Reason);

        var withoutAssignment = EveryoneUpdate().RemoveAssignment("asg-everyone").Engine();
        Assert.Equal(DecisionReasonCodes.NoGrant, withoutAssignment.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Reason);
    }
}
