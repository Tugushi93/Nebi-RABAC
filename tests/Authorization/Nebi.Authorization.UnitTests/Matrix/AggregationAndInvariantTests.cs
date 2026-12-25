using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.UnitTests.Builders;
using Nebi.Authorization.UnitTests.Engine;
using static Nebi.Authorization.UnitTests.Builders.Scenarios;

namespace Nebi.Authorization.UnitTests.Matrix;

/// <summary>
/// How grants add up, and the properties that must hold however they are arranged: order,
/// duplication, unrelated configuration, isolation, revocation.
/// </summary>
/// <remarks>
/// Every property is checked by deciding a fixed set of questions over two configurations that
/// ought to be equivalent, or over a configuration before and after a change that ought to be
/// irrelevant, and comparing the full outcome — allowed, reason and provenance — not a single
/// bit. The permutations are deterministic: the seeds are literal.
/// </remarks>
public class AggregationAndInvariantTests
{
    /// <summary>The questions every property is asked over: one per product, dimension and outcome.</summary>
    private static readonly AuthorizationDecisionInput[] Questions =
    [
        Decisions.Ask(Manager, OrgA, Hr, EmployeeUpdate, "Person", Finance1),
        Decisions.Ask(Manager, OrgA, Hr, EmployeeUpdate, "Person", Eng1),
        Decisions.Ask(Manager, OrgA, Hr, EmployeeUpdate, "Person", Sales1),
        Decisions.Ask(Manager, OrgA, Hr, EmployeeRead, "Person", Finance1),
        Decisions.Ask(Manager, OrgA, Hr, EmployeeRead, "Person", Eng1),
        Decisions.Ask(Manager, OrgA, Hr, EmployeeList),
        Decisions.Ask(Manager, OrgA, Hr, BrandReportRead, "Brand", BrandA1),
        Decisions.Ask(Manager, OrgA, Hr, BrandReportRead, "Brand", BrandA2),
        Decisions.Ask(Manager, OrgA, Hr, EmployeeUpdate, "Person", FinanceB),
        Decisions.Ask(Outsider, OrgB, Hr, EmployeeUpdate, "Person", FinanceB),
        Decisions.Ask(Self, OrgA, Hr, EmployeeRead, "Person", SelfRecord)
    ];

    /// <summary>A configuration with several grants, overlapping reaches and both dimensions.</summary>
    private static AccessConfigurationBuilder Rich() => HrScenario()
        .Group("grp-a-two", OrgA, Hr, Manager)
        .Group("grp-a-three", OrgA, Hr, Manager)
        .Assign("asg-update-finance", "grp-a-managers", "role-a-updater", GroupRow(DgFinance), PersonRow(Eng1))
        .Assign("asg-read-everyone", "grp-a-two", "role-a-reader", Everyone)
        .Assign("asg-manager-finance", "grp-a-three", "role-a-manager", GroupRow(DgFinance))
        .Assign("asg-brand", "grp-a-managers", "role-a-brand", BrandRow(BrandA1))
        .Assign("asg-self", "grp-a-self", "role-a-reader", SelfRow)
        .Assign("asg-b", "grp-b-managers", "role-b-manager", Everyone);

    private static IReadOnlyList<(bool Allowed, string Reason, string[] Via)> Outcomes(IAuthorizationDecisionService engine)
        => [.. Questions.Select(question =>
        {
            var result = engine.Decide(question);
            return (result.Allowed, result.Reason, result.Via.OrderBy(id => id, StringComparer.Ordinal).ToArray());
        })];

    /// <summary>
    /// The same verdict and the same reason for every question, and the same provenance wherever
    /// provenance is a set.
    /// </summary>
    /// <remarks>
    /// A scoped Allow names the one assignment that reached the target; when two could have, the
    /// engine names the first it enumerated. That is diagnostic detail, and it is the one place
    /// where row order is visible. It is held to the weaker rule here — exactly one assignment,
    /// and one that genuinely carries the permission — and reported as such.
    /// </remarks>
    private static void AssertSameOutcomes(IAuthorizationDecisionService expected, IAuthorizationDecisionService actual)
    {
        var left = Outcomes(expected);
        var right = Outcomes(actual);

        for (var index = 0; index < Questions.Length; index++)
        {
            Assert.Equal(left[index].Allowed, right[index].Allowed);
            Assert.Equal(left[index].Reason, right[index].Reason);

            if (!right[index].Allowed || Questions[index].TargetId is null)
            {
                Assert.Equal(left[index].Via, right[index].Via);
            }
            else
            {
                var named = Assert.Single(right[index].Via);
                Assert.Contains(named, Carrying(actual, Questions[index]));
                Assert.Contains(named, Carrying(expected, Questions[index]));
            }
        }
    }

    /// <summary>
    /// Every assignment carrying the question's permission, read from the engine's own denial
    /// for a target of the other organization, which names all of them.
    /// </summary>
    private static string[] Carrying(IAuthorizationDecisionService engine, AuthorizationDecisionInput question)
    {
        var elsewhere = question.OrganizationId == OrgA
            ? (question.TargetType == "Brand" ? BrandB1 : FinanceB)
            : (question.TargetType == "Brand" ? BrandA1 : Finance1);

        var denial = engine.Decide(question with { TargetId = elsewhere });

        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, denial.Reason);
        return [.. denial.Via];
    }

    [Fact]
    public void The_rich_configuration_decides_as_the_business_rules_say()
    {
        // Pinned once, so the property tests below compare against something known rather than
        // against each other alone.
        var outcomes = Outcomes(Rich().Engine());

        // Two assignments reach Finance1; a scoped Allow names the one that reached first.
        Assert.True(outcomes[0].Allowed);
        Assert.Contains(Assert.Single(outcomes[0].Via), new[] { "asg-manager-finance", "asg-update-finance" });
        Expect(outcomes[1], true, DecisionReasonCodes.Allowed, "asg-update-finance");
        Expect(outcomes[2], false, DecisionReasonCodes.TargetOutsideScope, "asg-manager-finance", "asg-update-finance");
        Assert.True(outcomes[3].Allowed);
        Assert.True(outcomes[4].Allowed);
        Expect(outcomes[5], true, DecisionReasonCodes.Allowed, "asg-manager-finance");
        Assert.True(outcomes[6].Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, outcomes[7].Reason);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, outcomes[8].Reason);
        Assert.True(outcomes[9].Allowed);
        Expect(outcomes[10], true, DecisionReasonCodes.Allowed, "asg-self");

        static void Expect((bool Allowed, string Reason, string[] Via) outcome, bool allowed, string reason, params string[] via)
        {
            Assert.Equal(allowed, outcome.Allowed);
            Assert.Equal(reason, outcome.Reason);
            Assert.Equal(via, outcome.Via);
        }
    }

    // ---- order independence ------------------------------------------------------------------------------------

    [Fact]
    public void Reversing_every_table_changes_no_decision()
        => AssertSameOutcomes(Rich().Engine(), TestEngine.Create(Rich().BuildReversed()));

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    [InlineData(2026)]
    [InlineData(99991)]
    public void Shuffling_every_table_changes_no_decision(int seed)
        => AssertSameOutcomes(Rich().Engine(), TestEngine.Create(Rich().BuildShuffled(seed)));

    [Fact]
    public void The_order_of_scope_rows_on_one_assignment_changes_nothing()
    {
        var forward = HrScenario().Assign("asg", "grp-a-managers", "role-a-updater", GroupRow(DgFinance), PersonRow(Eng1), GroupRow(DgEmpty)).Engine();
        var backward = HrScenario().Assign("asg", "grp-a-managers", "role-a-updater", GroupRow(DgEmpty), PersonRow(Eng1), GroupRow(DgFinance)).Engine();

        foreach (var employee in new[] { Finance1, Finance2, Eng1, Sales1 })
        {
            Assert.Equal(forward.Person(Manager, OrgA, Hr, EmployeeUpdate, employee).Reason, backward.Person(Manager, OrgA, Hr, EmployeeUpdate, employee).Reason);
        }
    }

    // ---- duplicate independence ------------------------------------------------------------------------------------

    [Fact]
    public void Duplicating_an_equivalent_assignment_through_another_group_expands_nothing()
    {
        var baseline = Rich().Engine();
        var duplicated = Rich()
            .Group("grp-a-duplicate", OrgA, Hr, Manager)
            .Assign("asg-update-finance-again", "grp-a-duplicate", "role-a-updater", GroupRow(DgFinance), PersonRow(Eng1))
            .Engine();

        var before = Outcomes(baseline);
        var after = Outcomes(duplicated);

        for (var index = 0; index < Questions.Length; index++)
        {
            // Same verdict and same reason everywhere; the duplicate may only ever appear as an
            // additional provenance entry, never change an outcome.
            Assert.Equal(before[index].Allowed, after[index].Allowed);
            Assert.Equal(before[index].Reason, after[index].Reason);

            if (after[index].Allowed && Questions[index].TargetId is not null)
            {
                Assert.Contains(Assert.Single(after[index].Via), Carrying(duplicated, Questions[index]));
            }
            else
            {
                Assert.Subset(after[index].Via.ToHashSet(), before[index].Via.ToHashSet());
            }
        }
    }

    [Fact]
    public void Duplicate_equivalent_scope_rows_grant_once_and_expand_nothing()
    {
        var engine = HrScenario().Assign("asg", "grp-a-managers", "role-a-updater", GroupRow(DgFinance), GroupRow(DgFinance), PersonRow(Finance1)).Engine();

        var inside = engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1);
        Assert.True(inside.Allowed);
        Assert.Equal(["asg"], inside.Via);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Eng1).Reason);
    }

    [Fact]
    public void A_permission_carried_twice_by_one_role_is_still_one_permission()
    {
        // The store refuses a duplicated RolePermission row, so the nearest reachable state is two
        // roles on one assignment chain each carrying the key: the result is one allow.
        var engine = Standard()
            .Role("role-a-reader-again", OrgA, Crm, CrmRead)
            .Assign("asg-again", "grp-a-readers", "role-a-reader-again")
            .Engine();

        var result = engine.Decide(Alice, OrgA, Crm, CrmRead);

        Assert.True(result.Allowed);
        Assert.Equal(DecisionReasonCodes.Allowed, result.Reason);
        Assert.Equal(DecisionReasonCodes.NoGrant, engine.Decide(Alice, OrgA, Crm, CrmUpdate).Reason);
    }

    // ---- unrelated configuration --------------------------------------------------------------------------------------

    [Fact]
    public void Adding_unrelated_permissions_roles_groups_and_scope_rows_changes_no_decision()
    {
        var unrelated = Rich()
            .Permission("hr.payroll.run", Hr, Nebi.AccessManagement.Core.Domain.Entities.ScopeDimension.Person)
            .Role("role-a-payroll", OrgA, Hr, "hr.payroll.run")
            .Group("grp-a-payroll", OrgA, Hr, Manager)
            .Assign("asg-payroll", "grp-a-payroll", "role-a-payroll", Everyone)
            .Group("grp-a-nobody", OrgA, Hr)
            .Assign("asg-nobody", "grp-a-nobody", "role-a-manager", Everyone)
            .Organization("org-z").Product("zeta").Enable("org-z", "zeta")
            .Engine();

        AssertSameOutcomes(Rich().Engine(), unrelated);
    }

    [Fact]
    public void Adding_an_unrelated_group_to_the_user_expands_no_tested_permission()
    {
        var result = Rich()
            .Group("grp-a-chat-like", OrgA, Hr, Manager)
            .Engine().Person(Manager, OrgA, Hr, EmployeeUpdate, Sales1);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    // ---- isolation ------------------------------------------------------------------------------------------------------

    [Fact]
    public void Changes_in_organization_B_change_nothing_in_organization_A()
    {
        var changedInB = Rich()
            .RemoveAssignment("asg-b")
            .Group("grp-b-two", OrgB, Hr, Outsider)
            .Assign("asg-b-two", "grp-b-two", "role-b-manager", PersonRow(FinanceB))
            .Department("dept-b-eng", OrgB).Employee("emp-b-eng", OrgB, "dept-b-eng")
            .Engine();

        var before = Outcomes(Rich().Engine());
        var after = Outcomes(changedInB);

        // Every org-a question: identical. The one org-b question changed on purpose.
        for (var index = 0; index < Questions.Length; index++)
        {
            if (Questions[index].OrganizationId == OrgA)
            {
                Assert.Equal(before[index].Allowed, after[index].Allowed);
                Assert.Equal(before[index].Reason, after[index].Reason);
                Assert.Equal(before[index].Via, after[index].Via);
            }
        }

        Assert.Equal(["asg-b-two"], after[9].Via);
    }

    [Fact]
    public void Changes_in_one_product_change_nothing_in_another()
    {
        var builder = Standard()
            .GroupMember("grp-a-chat", Alice)
            .Assign("asg-a-chat", "grp-a-chat", "role-a-chat");

        var before = builder.Engine();
        Assert.True(before.Decide(Alice, OrgA, Crm, CrmRead).Allowed);
        Assert.True(before.Decide(Alice, OrgA, Chat, ChatSend).Allowed);

        var chatRevoked = builder.RemoveAssignment("asg-a-chat").RemoveEnablement(OrgA, Chat).Engine();

        Assert.True(chatRevoked.Decide(Alice, OrgA, Crm, CrmRead).Allowed);
        Assert.Equal(DecisionReasonCodes.ProductNotEnabledForOrganization, chatRevoked.Decide(Alice, OrgA, Chat, ChatSend).Reason);
    }

    [Fact]
    public void Disabling_one_of_several_enabled_products_leaves_the_others_decided_as_before()
    {
        var engine = Brands()
            .Assign("asg-egofi", "grp-a-egofi", "role-a-egofi-reader", AllBrands)
            .Assign("asg-tikito", "grp-a-tikito", "role-a-tikito-reader", AllBrands)
            .Assign("asg-unbox", "grp-a-unbox", "role-a-unbox-reader", AllBrands)
            .RemoveEnablement(OrgA, Tikito).Enable(OrgA, Tikito, active: false)
            .Engine();

        Assert.True(engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Allowed);
        Assert.Equal(DecisionReasonCodes.ProductNotEnabledForOrganization, engine.Brand(Merchant, OrgA, Tikito, TikitoRead, Brand1).Reason);
        Assert.True(engine.Brand(Merchant, OrgA, Unbox, UnboxRead, Brand1).Allowed);
    }

    // ---- revocation ---------------------------------------------------------------------------------------------------------

    [Fact]
    public void Removing_one_of_two_supporting_grants_keeps_access_and_removing_the_last_revokes_it()
    {
        var two = Rich();
        var one = Rich().RemoveAssignment("asg-manager-finance");
        var none = Rich().RemoveAssignment("asg-manager-finance").RemoveAssignment("asg-update-finance");

        // Both assignments carry update: a denial for a target neither reaches names them both.
        Assert.Equal(2, two.Engine().Person(Manager, OrgA, Hr, EmployeeUpdate, Sales1).Via.Count);
        Assert.True(two.Engine().Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Allowed);

        var remaining = one.Engine().Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1);
        Assert.True(remaining.Allowed);
        Assert.Equal(["asg-update-finance"], remaining.Via);

        var revoked = none.Engine().Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1);
        Assert.False(revoked.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, revoked.Reason);
    }

    // ---- provenance ---------------------------------------------------------------------------------------------------------

    [Fact]
    public void An_allow_names_only_assignments_that_both_carry_the_permission_and_reach_the_target()
    {
        var result = Rich().Engine().Person(Manager, OrgA, Hr, EmployeeUpdate, Eng1);

        Assert.True(result.Allowed);
        Assert.Equal(["asg-update-finance"], result.Via);
    }

    [Fact]
    public void An_unscoped_allow_names_every_assignment_carrying_the_permission_and_no_other()
    {
        var result = Rich().Engine().Decide(Manager, OrgA, Hr, EmployeeList);

        Assert.True(result.Allowed);
        Assert.Equal(["asg-manager-finance"], result.Via);
    }

    [Fact]
    public void A_scope_denial_names_the_assignments_considered_and_a_grant_denial_names_none()
    {
        var engine = Rich().Engine();

        var outside = engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Sales1);
        Assert.Equal(["asg-manager-finance", "asg-update-finance"], outside.Via.OrderBy(id => id, StringComparer.Ordinal));

        var noGrant = engine.Decide(Manager, OrgA, Hr, "hr.profile.read");
        Assert.Equal(DecisionReasonCodes.UnknownPermission, noGrant.Reason);
        Assert.Empty(noGrant.Via);

        Assert.Empty(engine.Person(Self, OrgA, Hr, EmployeeUpdate, SelfRecord).Via);
    }

    // ---- aggregation across memberships and products ------------------------------------------------------------------------

    [Fact]
    public void Grants_in_two_organizations_are_held_separately_by_the_same_person()
    {
        var engine = Rich().Member(Manager, OrgB).GroupMember("grp-b-managers", Manager).Engine();

        Assert.True(engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Allowed);
        Assert.True(engine.Person(Manager, OrgB, Hr, EmployeeUpdate, FinanceB).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Manager, OrgA, Hr, EmployeeUpdate, FinanceB).Reason);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Manager, OrgB, Hr, EmployeeUpdate, Finance1).Reason);
    }
}
