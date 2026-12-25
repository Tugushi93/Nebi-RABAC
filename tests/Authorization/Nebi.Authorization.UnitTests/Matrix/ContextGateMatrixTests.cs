using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.UnitTests.Builders;
using Nebi.Authorization.UnitTests.Engine;
using static Nebi.Authorization.UnitTests.Builders.Scenarios;

namespace Nebi.Authorization.UnitTests.Matrix;

/// <summary>
/// Every combination of the five context gates, decided by the real engine over a complete
/// RBAC chain, so that only the gates can be what refuses.
/// </summary>
/// <remarks>
/// <para>
/// The expected reason for each combination comes from the documented gate order (central
/// authorization package §5.2, folded in at the front of the decision as the module's
/// <c>DecisionReasonCodes</c> describe): the user is checked before the organization, the
/// organization before the membership, the membership before the product, the product before
/// the organization's subscription to it. The table is written out here as a business rule; it
/// is not computed by calling anything in production.
/// </para>
/// <para>
/// 3 × 3 × 3 × 3 × 3 = 243 raw combinations. A membership row cannot exist without its user and
/// organization, and a subscription row cannot exist without its organization and product, so
/// those combinations are not configurations at all and are excluded, leaving the ones the
/// store can actually hold. <see cref="The_matrix_is_the_size_it_claims_to_be"/> states the
/// numbers so the exclusion is visible rather than silent.
/// </para>
/// </remarks>
public class ContextGateMatrixTests
{
    public enum Presence { Active, Disabled, Missing }

    public static TheoryData<Presence, Presence, Presence, Presence, Presence> Combinations
    {
        get
        {
            var data = new TheoryData<Presence, Presence, Presence, Presence, Presence>();

            foreach (var (user, organization, membership, product, subscription) in ValidCombinations())
            {
                data.Add(user, organization, membership, product, subscription);
            }

            return data;
        }
    }

    public const int RawCombinations = 243;

    public static IEnumerable<(Presence User, Presence Organization, Presence Membership, Presence Product, Presence Subscription)> ValidCombinations()
    {
        var all = Enum.GetValues<Presence>();

        foreach (var user in all)
        foreach (var organization in all)
        foreach (var membership in all)
        foreach (var product in all)
        foreach (var subscription in all)
        {
            // A membership joins a user to an organization; without either there is no row to be
            // active or disabled. The same for a subscription and its organization and product.
            var membershipPossible = membership == Presence.Missing || (user != Presence.Missing && organization != Presence.Missing);
            var subscriptionPossible = subscription == Presence.Missing || (organization != Presence.Missing && product != Presence.Missing);

            if (membershipPossible && subscriptionPossible)
            {
                yield return (user, organization, membership, product, subscription);
            }
        }
    }

    /// <summary>The documented precedence, as a rule rather than as code borrowed from the engine.</summary>
    public static string ExpectedReason(Presence user, Presence organization, Presence membership, Presence product, Presence subscription)
    {
        if (user == Presence.Missing) return DecisionReasonCodes.UnknownUser;
        if (user == Presence.Disabled) return DecisionReasonCodes.UserDisabled;
        if (organization == Presence.Missing) return DecisionReasonCodes.UnknownOrganization;
        if (organization == Presence.Disabled) return DecisionReasonCodes.OrganizationDisabled;
        if (membership != Presence.Active) return DecisionReasonCodes.OrganizationNotAMember;
        if (product == Presence.Missing) return DecisionReasonCodes.UnknownProduct;
        if (product == Presence.Disabled) return DecisionReasonCodes.ProductInactive;
        if (subscription != Presence.Active) return DecisionReasonCodes.ProductNotEnabledForOrganization;
        return DecisionReasonCodes.Allowed;
    }

    [Fact]
    public void The_matrix_is_the_size_it_claims_to_be()
    {
        var valid = ValidCombinations().ToArray();

        // 243 raw; the membership rule removes the rows where it is present but the user or the
        // organization is not; the subscription rule does the same for the organization and the
        // product. 107 remain: that is what the store can hold, and all of it is executed below.
        Assert.Equal(RawCombinations, Enum.GetValues<Presence>().Length * 81);
        Assert.Equal(107, valid.Length);
        Assert.Equal(107, Combinations.Count);
        Assert.Single(valid, combination => ExpectedReason(combination.User, combination.Organization, combination.Membership, combination.Product, combination.Subscription) == DecisionReasonCodes.Allowed);
    }

    [Theory]
    [MemberData(nameof(Combinations))]
    public void Every_context_combination_is_decided_by_the_documented_gate_order(
        Presence user, Presence organization, Presence membership, Presence product, Presence subscription)
    {
        var builder = new AccessConfigurationBuilder().Organization(OrgB);

        if (user != Presence.Missing) builder.User(Alice, user == Presence.Active);
        if (organization != Presence.Missing) builder.Organization(OrgA, organization == Presence.Active);
        if (membership != Presence.Missing) builder.Member(Alice, OrgA, membership == Presence.Active);
        if (product != Presence.Missing) builder.Product(Crm, product == Presence.Active).Permission(CrmRead, Crm);
        if (subscription != Presence.Missing) builder.Enable(OrgA, Crm, subscription == Presence.Active);

        // The complete chain, wherever the rows can exist: a role carrying the key, a group the
        // user is in, and the assignment joining them. A permission, a role and a group belong to
        // a product, so without the product row none of them can exist. Only the gates are left
        // to refuse.
        if (organization != Presence.Missing && product != Presence.Missing)
        {
            builder.Role("role-a-reader", OrgA, Crm, CrmRead);
            builder.Group("grp-a-readers", OrgA, Crm, membership == Presence.Missing ? [] : [Alice]);
            builder.Assign("asg-a-readers", "grp-a-readers", "role-a-reader");
        }

        var result = builder.Engine().Decide(Alice, OrgA, Crm, CrmRead);
        var expected = ExpectedReason(user, organization, membership, product, subscription);

        Assert.Equal(expected, result.Reason);
        Assert.Equal(expected == DecisionReasonCodes.Allowed, result.Allowed);

        if (result.Allowed)
        {
            Assert.Equal(["asg-a-readers"], result.Via);
        }
        else
        {
            // A context refusal names no assignment: nothing was evaluated.
            Assert.Empty(result.Via);
        }
    }

    // ---- the status matrix a reviewer reads by name --------------------------------------------------

    [Fact]
    public void Active_user_with_a_valid_permission_is_allowed()
        => Assert.True(Standard().Engine().Decide(Alice, OrgA, Crm, CrmRead).Allowed);

    [Fact]
    public void Disabled_user_with_a_valid_permission_is_denied_as_user_disabled()
    {
        var result = Standard().User("dormant", active: false).Member("dormant", OrgA).GroupMember("grp-a-readers", "dormant")
            .Engine().Decide("dormant", OrgA, Crm, CrmRead);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.UserDisabled, result.Reason);
    }

    [Fact]
    public void Disabled_user_with_multiple_valid_assignments_and_a_global_scope_is_still_denied()
    {
        // Every row says yes except the account itself.
        var builder = HrScenario()
            .User("dormant", active: false).Member("dormant", OrgA)
            .Group("grp-a-dormant-1", OrgA, Hr, "dormant")
            .Group("grp-a-dormant-2", OrgA, Hr, "dormant")
            .Assign("asg-dormant-1", "grp-a-dormant-1", "role-a-manager", Everyone)
            .Assign("asg-dormant-2", "grp-a-dormant-2", "role-a-updater", GroupRow(DgFinance));

        var result = builder.Engine().Person("dormant", OrgA, Hr, EmployeeUpdate, Finance1);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.UserDisabled, result.Reason);
        Assert.Empty(result.Via);
    }

    [Fact]
    public void Unknown_user_with_an_otherwise_valid_assignment_is_denied_as_unknown_user()
    {
        // The group lists a membership identifier whose user row does not exist: the store refuses
        // such a configuration, so the closest reachable state is a user the configuration has
        // never heard of asking about a group that is complete for everyone else.
        var result = Standard().Engine().Decide("ghost", OrgA, Crm, CrmRead);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.UnknownUser, result.Reason);
    }

    [Fact]
    public void Active_user_in_no_group_is_denied_as_no_grant()
    {
        var result = Standard().Engine().Decide(Bob, OrgA, Crm, CrmRead);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, result.Reason);
        Assert.Empty(result.Via);
    }

    [Fact]
    public void Active_user_in_a_group_without_a_role_is_denied_as_no_grant()
    {
        var result = Standard().Group("grp-a-idle", OrgA, Crm, Bob).Engine().Decide(Bob, OrgA, Crm, CrmRead);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, result.Reason);
    }

    [Fact]
    public void Active_user_with_a_role_without_the_permission_is_denied_as_no_grant()
    {
        var result = Standard()
            .Role("role-a-empty", OrgA, Crm)
            .Group("grp-a-empty-role", OrgA, Crm, Bob)
            .Assign("asg-a-empty", "grp-a-empty-role", "role-a-empty")
            .Engine().Decide(Bob, OrgA, Crm, CrmRead);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, result.Reason);
        Assert.Empty(result.Via);
    }

    [Fact]
    public void User_in_one_organization_cannot_act_in_another()
    {
        // Alice is a member of org-a only. Selecting org-b is not belonging to it.
        var result = Standard().Engine().Decide(Alice, OrgB, Crm, CrmRead);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.OrganizationNotAMember, result.Reason);
    }

    [Fact]
    public void User_in_several_organizations_is_decided_per_organization()
    {
        // Bob holds a reader role in org-b and nothing in org-a.
        var engine = Standard().GroupMember("grp-b-readers", Bob).Engine();

        Assert.True(engine.Decide(Bob, OrgB, Crm, CrmRead).Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, engine.Decide(Bob, OrgA, Crm, CrmRead).Reason);
    }

    [Fact]
    public void Disabling_membership_in_one_organization_leaves_access_in_another_intact()
    {
        var tables = Standard()
            .GroupMember("grp-a-readers", Bob)
            .GroupMember("grp-b-readers", Bob)
            .Build();

        var before = TestEngine.Create(tables);
        Assert.True(before.Decide(Bob, OrgA, Crm, CrmRead).Allowed);
        Assert.True(before.Decide(Bob, OrgB, Crm, CrmRead).Allowed);

        var disabledInA = TestEngine.Create(tables with
        {
            OrganizationMemberships = [.. tables.OrganizationMemberships.Select(membership =>
                membership.MembershipId == AccessConfigurationBuilder.MembershipId(Bob, OrgA)
                    ? membership with { Status = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus.Disabled }
                    : membership)]
        });

        Assert.Equal(DecisionReasonCodes.OrganizationNotAMember, disabledInA.Decide(Bob, OrgA, Crm, CrmRead).Reason);
        Assert.True(disabledInA.Decide(Bob, OrgB, Crm, CrmRead).Allowed);
    }

    [Fact]
    public void Identical_role_group_and_permission_names_in_two_organizations_are_still_separate_grants()
    {
        // Both organizations have a group and a role called exactly the same thing, carrying the
        // same key. Carol's grant is org-b's; it says nothing about org-a.
        var engine = new AccessConfigurationBuilder()
            .Organization(OrgA).Organization(OrgB)
            .User(Carol).Member(Carol, OrgA).Member(Carol, OrgB)
            .Product(Crm).Enable(OrgA, Crm).Enable(OrgB, Crm)
            .Permission(CrmRead, Crm)
            .Role("role-a-readers", OrgA, Crm, CrmRead)
            .Role("role-b-readers", OrgB, Crm, CrmRead)
            .Group("grp-a-readers", OrgA, Crm)
            .Group("grp-b-readers", OrgB, Crm, Carol)
            .Assign("asg-a", "grp-a-readers", "role-a-readers")
            .Assign("asg-b", "grp-b-readers", "role-b-readers")
            .Engine();

        Assert.True(engine.Decide(Carol, OrgB, Crm, CrmRead).Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, engine.Decide(Carol, OrgA, Crm, CrmRead).Reason);
    }

    // ---- precedence below the context: the permission and the grant ---------------------------------

    [Fact]
    public void A_disabled_user_is_reported_before_an_unknown_permission()
    {
        var result = Standard().User("dormant", active: false).Member("dormant", OrgA)
            .Engine().Decide("dormant", OrgA, Crm, "crm.customer.annihilate");

        Assert.Equal(DecisionReasonCodes.UserDisabled, result.Reason);
    }

    [Fact]
    public void An_unknown_permission_is_reported_before_a_missing_grant()
        => Assert.Equal(DecisionReasonCodes.UnknownPermission, Standard().Engine().Decide(Bob, OrgA, Crm, "crm.customer.annihilate").Reason);

    [Fact]
    public void A_retired_permission_is_unknown_even_when_a_role_still_carries_it()
    {
        var result = Standard()
            .Permission("crm.customer.export", Crm, active: false)
            .RolePermission("role-a-reader", "crm.customer.export")
            .Engine().Decide(Alice, OrgA, Crm, "crm.customer.export");

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.UnknownPermission, result.Reason);
    }

    [Fact]
    public void A_permission_of_another_product_is_a_mismatch_before_a_missing_grant()
    {
        // The key is real and Alice does not hold it; the product it belongs to is what is reported.
        var result = Standard().Engine().Decide(Alice, OrgA, Crm, ChatSend);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.PermissionProductMismatch, result.Reason);
    }

    [Fact]
    public void A_product_the_organization_lost_is_reported_before_the_permission_is_looked_at()
    {
        var result = Standard().RemoveEnablement(OrgA, Crm).Enable(OrgA, Crm, active: false)
            .Engine().Decide(Alice, OrgA, Crm, "crm.customer.annihilate");

        Assert.Equal(DecisionReasonCodes.ProductNotEnabledForOrganization, result.Reason);
    }
}
