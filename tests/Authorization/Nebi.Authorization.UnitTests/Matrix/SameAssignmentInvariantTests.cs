using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.UnitTests.Builders;
using static Nebi.Authorization.UnitTests.Builders.Scenarios;

namespace Nebi.Authorization.UnitTests.Matrix;

/// <summary>
/// The required permission and the matching scope must originate from the same assignment.
/// </summary>
/// <remarks>
/// "Can update employees" from one assignment plus "reaches Finance" from another is not "can
/// update Finance employees". Every scenario here puts the two halves on different assignments
/// of the same person and expects the engine to refuse the combination, while still allowing
/// what each assignment grants on its own.
/// </remarks>
public class SameAssignmentInvariantTests
{
    // ---- Scenario A: update@Finance and read@Engineering on two assignments ---------------------------

    private static AccessConfigurationBuilder ScenarioA() => HrScenario()
        .Group("grp-a-readers", OrgA, Hr, Manager)
        .Assign("asg-update-finance", "grp-a-managers", "role-a-updater", GroupRow(DgFinance))
        .Assign("asg-read-engineering", "grp-a-readers", "role-a-reader", GroupRow(DgEngineering));

    [Theory]
    [InlineData(EmployeeUpdate, Finance1, true)]
    [InlineData(EmployeeUpdate, Eng1, false)]
    [InlineData(EmployeeRead, Finance1, false)]
    [InlineData(EmployeeRead, Eng1, true)]
    public void Scenario_A_each_permission_reaches_only_its_own_assignments_scope(string permission, string employee, bool allowed)
    {
        var result = ScenarioA().Engine().Person(Manager, OrgA, Hr, permission, employee);

        Assert.Equal(allowed, result.Allowed);

        if (allowed)
        {
            Assert.Equal([permission == EmployeeUpdate ? "asg-update-finance" : "asg-read-engineering"], result.Via);
        }
        else
        {
            // The reach exists — on the other assignment. For this permission the target is outside
            // every reach configured for it, which is what is reported.
            Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
        }
    }

    // ---- Scenario B: update with no scope, read with Finance ---------------------------------------------

    [Fact]
    public void Scenario_B_an_unscoped_update_cannot_borrow_the_reach_of_a_scoped_read()
    {
        var engine = HrScenario()
            .Group("grp-a-readers", OrgA, Hr, Manager)
            .Assign("asg-update-unscoped", "grp-a-managers", "role-a-updater")
            .Assign("asg-read-finance", "grp-a-readers", "role-a-reader", GroupRow(DgFinance))
            .Engine();

        var update = engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1);

        Assert.False(update.Allowed);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, update.Reason);
        Assert.Equal(["asg-update-unscoped"], update.Via);

        // The read is still exactly what its own assignment says.
        Assert.True(engine.Person(Manager, OrgA, Hr, EmployeeRead, Finance1).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Manager, OrgA, Hr, EmployeeRead, Eng1).Reason);
    }

    // ---- Scenario C: the same permission on two assignments with different reaches -------------------------

    private static AccessConfigurationBuilder ScenarioC() => HrScenario()
        .Group("grp-a-updaters-2", OrgA, Hr, Manager)
        .Assign("asg-update-finance", "grp-a-managers", "role-a-updater", GroupRow(DgFinance))
        .Assign("asg-update-engineering", "grp-a-updaters-2", "role-a-updater", GroupRow(DgEngineering));

    [Theory]
    [InlineData(Finance1, true, "asg-update-finance")]
    [InlineData(Eng1, true, "asg-update-engineering")]
    [InlineData(Sales1, false, null)]
    public void Scenario_C_the_same_permission_on_two_assignments_reaches_the_union_and_nothing_more(string employee, bool allowed, string? via)
    {
        var result = ScenarioC().Engine().Person(Manager, OrgA, Hr, EmployeeUpdate, employee);

        Assert.Equal(allowed, result.Allowed);

        if (allowed)
        {
            // Provenance names the one assignment that reached, never the other.
            Assert.Equal([via!], result.Via);
        }
        else
        {
            Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
            Assert.Equal(["asg-update-engineering", "asg-update-finance"], result.Via.OrderBy(id => id, StringComparer.Ordinal));
        }
    }

    // ---- Scenario D: a Brand-scoped product -------------------------------------------------------------------

    private static AccessConfigurationBuilder ScenarioD() => Brands()
        .Assign("asg-read-brand-1", "grp-a-egofi", "role-a-egofi-reader", BrandRow(Brand1))
        .Role("role-a-egofi-updater", OrgA, EgoFi, EgoFiUpdate)
        .Assign("asg-update-brand-2", "grp-a-egofi-2", "role-a-egofi-updater", BrandRow(Brand2));

    [Theory]
    [InlineData(EgoFiRead, Brand1, true)]
    [InlineData(EgoFiRead, Brand2, false)]
    [InlineData(EgoFiUpdate, Brand1, false)]
    [InlineData(EgoFiUpdate, Brand2, true)]
    public void Scenario_D_brand_reaches_belong_to_their_own_assignment(string permission, string brand, bool allowed)
    {
        var result = ScenarioD().Engine().Brand(Merchant, OrgA, EgoFi, permission, brand);

        Assert.Equal(allowed, result.Allowed);
        Assert.Equal(allowed ? DecisionReasonCodes.Allowed : DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    // ---- more assignments, more groups, more roles ------------------------------------------------------------

    [Fact]
    public void Three_assignments_each_contribute_only_their_own_reach()
    {
        var engine = HrScenario()
            .Group("grp-a-two", OrgA, Hr, Manager)
            .Group("grp-a-three", OrgA, Hr, Manager)
            .Assign("asg-update-finance", "grp-a-managers", "role-a-updater", GroupRow(DgFinance))
            .Assign("asg-read-engineering", "grp-a-two", "role-a-reader", GroupRow(DgEngineering))
            .Assign("asg-list", "grp-a-three", "role-a-manager")
            .Engine();

        // The third assignment carries update, read, list and profile with no reach at all. It adds
        // the unscoped profile key and nothing else: it must not let update reach Engineering, read
        // reach Finance, or the listing reach anybody.
        Assert.True(engine.Decide(Manager, OrgA, Hr, ProfileRead).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetMissing, engine.Decide(Manager, OrgA, Hr, EmployeeList).Reason);
        Assert.True(engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Allowed);
        Assert.True(engine.Person(Manager, OrgA, Hr, EmployeeRead, Eng1).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Eng1).Reason);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Manager, OrgA, Hr, EmployeeRead, Finance1).Reason);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Sales1).Reason);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(8)]
    public void Three_carrying_assignments_reach_the_same_union_and_name_the_same_provenance_in_every_table_order(int seed)
    {
        // Three assignments carry read: Finance, Engineering and one named Sales person. The decision,
        // the listing and the summary must not depend on the order the rows were stored in.
        var builder = HrScenario()
            .Group("grp-a-two", OrgA, Hr, Manager)
            .Group("grp-a-three", OrgA, Hr, Manager)
            .Assign("asg-read-finance", "grp-a-managers", "role-a-reader", GroupRow(DgFinance))
            .Assign("asg-read-engineering", "grp-a-two", "role-a-reader", GroupRow(DgEngineering))
            .Assign("asg-read-sales", "grp-a-three", "role-a-reader", PersonRow(Sales1));
        var ordered = builder.Engine();
        var shuffled = Engine.TestEngine.Create(builder.BuildShuffled(seed));

        foreach (var engine in new[] { ordered, shuffled })
        {
            Assert.Equal(["asg-read-finance"], engine.Person(Manager, OrgA, Hr, EmployeeRead, Finance1).Via);
            Assert.Equal(["asg-read-engineering"], engine.Person(Manager, OrgA, Hr, EmployeeRead, Eng1).Via);
            Assert.Equal(["asg-read-sales"], engine.Person(Manager, OrgA, Hr, EmployeeRead, Sales1).Via);
            Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Manager, OrgA, Hr, EmployeeRead, FinanceB).Reason);

            var listing = engine.ResolveScope(new ScopeResolutionInput { UserId = Manager, OrganizationId = OrgA, ProductId = Hr, PermissionKey = EmployeeRead });
            Assert.Equal([DgEngineering, DgFinance], listing.Scope!.DirectoryGroupIds);
            Assert.Equal([Sales1], listing.Scope.PersonIds);
            Assert.Equal(["asg-read-engineering", "asg-read-finance", "asg-read-sales"], listing.Via);
        }
    }

    [Fact]
    public void Two_roles_in_one_group_are_two_assignments_with_separate_reaches()
    {
        // The same group holds the updater role reaching Finance and the reader role reaching
        // Engineering. Sharing a group shares nothing: each assignment keeps its own reach.
        var engine = HrScenario()
            .Assign("asg-update-finance", "grp-a-managers", "role-a-updater", GroupRow(DgFinance))
            .Assign("asg-read-engineering", "grp-a-managers", "role-a-reader", GroupRow(DgEngineering))
            .Engine();

        Assert.True(engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Eng1).Reason);
        Assert.True(engine.Person(Manager, OrgA, Hr, EmployeeRead, Eng1).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Manager, OrgA, Hr, EmployeeRead, Finance1).Reason);
    }

    [Fact]
    public void Overlapping_reaches_on_two_carrying_assignments_allow_through_whichever_reaches()
    {
        var engine = HrScenario()
            .Group("grp-a-two", OrgA, Hr, Manager)
            .Assign("asg-one", "grp-a-managers", "role-a-updater", GroupRow(DgFinance), PersonRow(Eng1))
            .Assign("asg-two", "grp-a-two", "role-a-updater", PersonRow(Finance1))
            .Engine();

        Assert.True(engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Allowed);
        Assert.True(engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance2).Allowed);
        Assert.True(engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Eng1).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Sales1).Reason);
    }

    [Fact]
    public void A_missing_scope_on_one_carrying_assignment_does_not_widen_the_other()
    {
        // Two assignments carry update: one reaches Finance, the other has no reach. The second
        // is not "unrestricted"; it reaches nothing, and the first still reaches only Finance.
        var engine = HrScenario()
            .Group("grp-a-two", OrgA, Hr, Manager)
            .Assign("asg-scoped", "grp-a-managers", "role-a-updater", GroupRow(DgFinance))
            .Assign("asg-unscoped", "grp-a-two", "role-a-updater")
            .Engine();

        Assert.True(engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Allowed);

        var outside = engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Eng1);
        Assert.False(outside.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, outside.Reason);
    }

    [Fact]
    public void A_reach_of_the_wrong_dimension_on_a_carrying_assignment_counts_for_nothing()
    {
        // The manager role carries update (Person). Its only reach is a Brand row. For a person
        // target that row is not a reach at all, so the permission has no reach configured.
        var engine = HrScenario()
            .RolePermission("role-a-updater", BrandReportRead)
            .Assign("asg-brand-only", "grp-a-managers", "role-a-updater", BrandRow(BrandA1))
            .Engine();

        var person = engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1);
        Assert.False(person.Allowed);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, person.Reason);

        // While the Brand permission on the same assignment is reached by that same row.
        Assert.True(engine.Brand(Manager, OrgA, Hr, BrandReportRead, BrandA1).Allowed);
    }

    [Fact]
    public void One_valid_assignment_among_several_invalid_ones_is_enough_and_is_the_one_named()
    {
        var engine = HrScenario()
            .Group("grp-a-two", OrgA, Hr, Manager)
            .Group("grp-a-three", OrgA, Hr, Manager)
            .Assign("asg-no-reach", "grp-a-managers", "role-a-updater")
            .Assign("asg-wrong-reach", "grp-a-two", "role-a-updater", GroupRow(DgSales))
            .Assign("asg-right-reach", "grp-a-three", "role-a-updater", PersonRow(Finance1))
            .Engine();

        var result = engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1);

        Assert.True(result.Allowed);
        Assert.Equal(["asg-right-reach"], result.Via);
    }

    [Fact]
    public void Removing_the_only_valid_assignment_leaves_the_invalid_ones_unable_to_combine()
    {
        var builder = HrScenario()
            .Group("grp-a-two", OrgA, Hr, Manager)
            .Group("grp-a-three", OrgA, Hr, Manager)
            .Assign("asg-no-reach", "grp-a-managers", "role-a-updater")
            .Assign("asg-reader-finance", "grp-a-two", "role-a-reader", GroupRow(DgFinance))
            .Assign("asg-right-reach", "grp-a-three", "role-a-updater", PersonRow(Finance1));

        Assert.True(builder.Engine().Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Allowed);

        var after = builder.RemoveAssignment("asg-right-reach").Engine().Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1);

        // What is left: update with no reach, and a reach of Finance on an assignment that does
        // not carry update. Neither alone allows and together they must not.
        Assert.False(after.Allowed);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, after.Reason);
        Assert.Equal(["asg-no-reach"], after.Via);
    }

    [Fact]
    public void An_unrelated_assignments_scope_never_appears_in_the_provenance_of_a_decision()
    {
        var engine = HrScenario()
            .Group("grp-a-readers", OrgA, Hr, Manager)
            .Assign("asg-update-finance", "grp-a-managers", "role-a-updater", GroupRow(DgFinance))
            .Assign("asg-read-everyone", "grp-a-readers", "role-a-reader", Everyone)
            .Engine();

        var denied = engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Eng1);

        Assert.False(denied.Allowed);
        Assert.Equal(["asg-update-finance"], denied.Via);
        Assert.DoesNotContain("asg-read-everyone", denied.Via);
    }
}
