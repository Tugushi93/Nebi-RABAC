using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.UnitTests.Builders;
using Nebi.Authorization.UnitTests.Engine;
using static Nebi.Authorization.UnitTests.Builders.Scenarios;

namespace Nebi.Authorization.UnitTests.Matrix;

/// <summary>
/// Configured versus effective: what the configuration grants, and what of it works right now.
/// </summary>
/// <remarks>
/// <para>
/// The administrative read answers a target-independent question. For a scope-bearing key,
/// "effective" means a reach is configured on an assignment that carries it — not that every
/// target is inside that reach. Each case therefore also asks the decision for a target, so the
/// two answers are shown to agree where they must and to differ where the contract says they do.
/// </para>
/// </remarks>
public class EffectivePermissionsTests
{
    private static EffectivePermissionsInput Of(string userId, string organizationId = OrgA, string productId = Scenarios.Hr)
        => new() { UserId = userId, OrganizationId = organizationId, ProductId = productId };

    private static AccessConfigurationBuilder Configured() => HrScenario()
        .Assign("asg-manager", "grp-a-managers", "role-a-manager", GroupRow(DgFinance))
        .Assign("asg-brand", "grp-a-managers", "role-a-brand", BrandRow(BrandA1));

    [Fact]
    public void Everything_configured_is_effective_when_every_gate_holds_and_every_reach_exists()
    {
        var engine = Configured().Engine();

        var result = engine.GetEffectivePermissions(Of(Manager));

        Assert.Equal(DecisionReasonCodes.Allowed, result.Reason);
        Assert.Equal([BrandReportRead, EmployeeList, EmployeeRead, EmployeeUpdate, ProfileRead], result.ConfiguredPermissions);
        Assert.Equal(result.ConfiguredPermissions, result.EffectivePermissions);
        Assert.Empty(result.IneffectivePermissions);

        Assert.Equal("Active", result.Context.UserStatus);
        Assert.Equal("Active", result.Context.OrganizationStatus);
        Assert.Equal("Active", result.Context.MembershipStatus);
        Assert.Equal("Active", result.Context.ProductStatus);
        Assert.True(result.Context.IsProductEnabled);

        var manager = Assert.Single(result.Assignments, assignment => assignment.AssignmentId == "asg-manager");
        Assert.Equal("grp-a-managers", manager.GroupId);
        Assert.Equal("grp-a-managers", manager.GroupName);
        Assert.Equal("role-a-manager", manager.RoleId);
        Assert.Equal("role-a-manager", manager.RoleName);
        Assert.Equal([EmployeeList, EmployeeRead, EmployeeUpdate, ProfileRead], manager.PermissionKeys);
        var reach = Assert.Single(manager.Scopes);
        Assert.Equal("DirectoryGroup", reach.Kind);
        Assert.Equal(DgFinance, reach.Value);

        // Effective says a reach exists; the decision still says where it ends.
        Assert.True(engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Eng1).Reason);
    }

    [Fact]
    public void Effective_is_always_a_subset_of_configured()
    {
        var result = Configured().RemoveScopes("asg-brand").Engine().GetEffectivePermissions(Of(Manager));

        Assert.Subset(result.ConfiguredPermissions.ToHashSet(), result.EffectivePermissions.ToHashSet());
        Assert.Equal(
            result.ConfiguredPermissions.Except(result.EffectivePermissions).OrderBy(key => key, StringComparer.Ordinal),
            result.IneffectivePermissions.Select(entry => entry.PermissionKey).OrderBy(key => key, StringComparer.Ordinal));
    }

    // ---- a gate above the configuration is off: configured stays, effective empties ----------------------------

    public static TheoryData<string, string> ContextFailures => new()
    {
        { "user", DecisionReasonCodes.UserDisabled },
        { "organization", DecisionReasonCodes.OrganizationDisabled },
        { "membership", DecisionReasonCodes.OrganizationNotAMember },
        { "product", DecisionReasonCodes.ProductInactive },
        { "subscription", DecisionReasonCodes.ProductNotEnabledForOrganization }
    };

    [Theory]
    [MemberData(nameof(ContextFailures))]
    public void A_switched_off_context_keeps_the_configuration_and_makes_every_key_ineffective_for_that_reason(string gate, string reason)
    {
        var tables = Configured().Build();
        var disabled = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus.Disabled;

        tables = gate switch
        {
            "user" => tables with { Users = [.. tables.Users.Select(user => user.UserId == Manager ? user with { Status = disabled } : user)] },
            "organization" => tables with { Organizations = [.. tables.Organizations.Select(organization => organization.OrganizationId == OrgA ? organization with { Status = disabled } : organization)] },
            "membership" => tables with { OrganizationMemberships = [.. tables.OrganizationMemberships.Select(membership => membership.UserId == Manager ? membership with { Status = disabled } : membership)] },
            "product" => tables with { Products = [.. tables.Products.Select(product => product with { Status = disabled })] },
            "subscription" => tables with { OrganizationProducts = [.. tables.OrganizationProducts.Select(link => link.OrganizationId == OrgA ? link with { Status = disabled } : link)] },
            _ => throw new ArgumentOutOfRangeException(nameof(gate))
        };

        var engine = TestEngine.Create(tables);
        var result = engine.GetEffectivePermissions(Of(Manager));

        Assert.Equal(reason, result.Reason);
        Assert.Equal([BrandReportRead, EmployeeList, EmployeeRead, EmployeeUpdate, ProfileRead], result.ConfiguredPermissions);
        Assert.Empty(result.EffectivePermissions);
        Assert.Equal(5, result.IneffectivePermissions.Count);
        Assert.All(result.IneffectivePermissions, entry => Assert.Equal(reason, entry.Reason));
        Assert.Equal(2, result.Assignments.Count);

        // And the decision refuses for the same reason, target or no target.
        Assert.Equal(reason, engine.Decide(Manager, OrgA, Hr, ProfileRead).Reason);
        Assert.Equal(reason, engine.ResolveScope(new ScopeResolutionInput { UserId = Manager, OrganizationId = OrgA, ProductId = Hr, PermissionKey = EmployeeList }).Reason);
        Assert.Equal(reason, engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Reason);
    }

    [Fact]
    public void The_context_summary_reports_each_gate_separately_even_when_an_earlier_one_failed()
    {
        var tables = Configured().Build();
        var disabled = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus.Disabled;

        var result = TestEngine.Create(tables with
        {
            Users = [.. tables.Users.Select(user => user.UserId == Manager ? user with { Status = disabled } : user)],
            OrganizationProducts = [.. tables.OrganizationProducts.Select(link => link.OrganizationId == OrgA ? link with { Status = disabled } : link)]
        }).GetEffectivePermissions(Of(Manager));

        Assert.Equal(DecisionReasonCodes.UserDisabled, result.Reason);
        Assert.Equal("Disabled", result.Context.UserStatus);
        Assert.Equal("Active", result.Context.OrganizationStatus);
        Assert.Equal("Active", result.Context.MembershipStatus);
        Assert.Equal("Active", result.Context.ProductStatus);
        Assert.False(result.Context.IsProductEnabled);
    }

    [Fact]
    public void Unknown_user_organization_and_product_are_reported_as_unknown_not_guessed()
    {
        var engine = Configured().Engine();

        var unknownUser = engine.GetEffectivePermissions(Of("ghost"));
        Assert.Equal(DecisionReasonCodes.UnknownUser, unknownUser.Reason);
        Assert.Equal("Unknown", unknownUser.Context.UserStatus);
        Assert.Null(unknownUser.Context.MembershipStatus);
        Assert.Empty(unknownUser.ConfiguredPermissions);
        Assert.Empty(unknownUser.Assignments);

        var unknownOrganization = engine.GetEffectivePermissions(Of(Manager, "org-nowhere"));
        Assert.Equal(DecisionReasonCodes.UnknownOrganization, unknownOrganization.Reason);
        Assert.Equal("Unknown", unknownOrganization.Context.OrganizationStatus);
        Assert.Null(unknownOrganization.Context.MembershipStatus);
        Assert.False(unknownOrganization.Context.IsProductEnabled);

        var unknownProduct = engine.GetEffectivePermissions(Of(Manager, OrgA, "billing"));
        Assert.Equal(DecisionReasonCodes.UnknownProduct, unknownProduct.Reason);
        Assert.Equal("Unknown", unknownProduct.Context.ProductStatus);
        Assert.False(unknownProduct.Context.IsProductEnabled);
    }

    [Fact]
    public void A_user_with_no_membership_here_is_reported_as_not_a_member_with_no_membership_status()
    {
        var result = Configured().Engine().GetEffectivePermissions(Of(Outsider, OrgA));

        Assert.Equal(DecisionReasonCodes.OrganizationNotAMember, result.Reason);
        Assert.Null(result.Context.MembershipStatus);
        Assert.Empty(result.ConfiguredPermissions);
    }

    [Fact]
    public void A_disabled_membership_is_reported_as_disabled_rather_than_absent()
    {
        var tables = Configured().Build();
        var result = TestEngine.Create(tables with
        {
            OrganizationMemberships = [.. tables.OrganizationMemberships.Select(membership =>
                membership.UserId == Manager ? membership with { Status = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus.Disabled } : membership)]
        }).GetEffectivePermissions(Of(Manager));

        Assert.Equal("Disabled", result.Context.MembershipStatus);
        Assert.Equal(5, result.ConfiguredPermissions.Count);
    }

    // ---- the key itself ------------------------------------------------------------------------------------------------

    [Fact]
    public void A_scope_bearing_key_with_no_reach_is_configured_but_ineffective_as_no_scope_row()
    {
        var engine = HrScenario().Assign("asg-manager", "grp-a-managers", "role-a-manager").Engine();

        var result = engine.GetEffectivePermissions(Of(Manager));

        Assert.Equal(DecisionReasonCodes.Allowed, result.Reason);
        Assert.Equal([EmployeeList, EmployeeRead, EmployeeUpdate, ProfileRead], result.ConfiguredPermissions);
        Assert.Equal([ProfileRead], result.EffectivePermissions);
        Assert.Equal(
            [(EmployeeList, DecisionReasonCodes.NoScopeRow), (EmployeeRead, DecisionReasonCodes.NoScopeRow), (EmployeeUpdate, DecisionReasonCodes.NoScopeRow)],
            result.IneffectivePermissions.Select(entry => (entry.PermissionKey, entry.Reason)));

        Assert.Equal(DecisionReasonCodes.NoScopeRow, engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Reason);
        Assert.True(engine.Decide(Manager, OrgA, Hr, ProfileRead).Allowed);
        // The collection key is in the same position: configured, with nothing to reach.
        Assert.Equal(DecisionReasonCodes.NoScopeRow, engine.ResolveScope(new ScopeResolutionInput { UserId = Manager, OrganizationId = OrgA, ProductId = Hr, PermissionKey = EmployeeList }).Reason);
    }

    [Fact]
    public void A_reach_of_the_wrong_dimension_does_not_make_a_key_effective()
    {
        // The only row on the manager assignment is a Brand row; the Person keys have no reach.
        var result = HrScenario().Assign("asg-manager", "grp-a-managers", "role-a-manager", BrandRow(BrandA1)).Engine().GetEffectivePermissions(Of(Manager));

        Assert.Equal([ProfileRead], result.EffectivePermissions);
    }

    [Fact]
    public void A_reach_on_another_assignment_does_not_make_a_key_effective()
    {
        // Same-assignment invariant, in the summary: the reader assignment reaches Finance, the
        // updater assignment reaches nothing. Update is ineffective.
        var engine = HrScenario()
            .Group("grp-a-readers", OrgA, Hr, Manager)
            .Assign("asg-update", "grp-a-managers", "role-a-updater")
            .Assign("asg-read", "grp-a-readers", "role-a-reader", GroupRow(DgFinance))
            .Engine();

        var result = engine.GetEffectivePermissions(Of(Manager));

        Assert.Equal([EmployeeRead], result.EffectivePermissions);
        var ineffective = Assert.Single(result.IneffectivePermissions);
        Assert.Equal(EmployeeUpdate, ineffective.PermissionKey);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, ineffective.Reason);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Reason);
    }

    [Fact]
    public void A_key_retired_from_the_catalog_is_configured_but_ineffective_as_unknown_permission()
    {
        var engine = HrScenario()
            .Permission("hr.employee.delete", Hr, Nebi.AccessManagement.MockData.Domain.Entities.ScopeDimension.Person, active: false)
            .RolePermission("role-a-manager", "hr.employee.delete")
            .Assign("asg-manager", "grp-a-managers", "role-a-manager", Everyone)
            .Engine();

        var result = engine.GetEffectivePermissions(Of(Manager));

        Assert.Contains("hr.employee.delete", result.ConfiguredPermissions);
        Assert.DoesNotContain("hr.employee.delete", result.EffectivePermissions);
        Assert.Contains(result.IneffectivePermissions, entry => entry.PermissionKey == "hr.employee.delete" && entry.Reason == DecisionReasonCodes.UnknownPermission);
        Assert.Equal(DecisionReasonCodes.UnknownPermission, engine.Person(Manager, OrgA, Hr, "hr.employee.delete", Finance1).Reason);
    }

    [Fact]
    public void A_key_whose_catalog_entry_is_retired_but_still_present_is_configured_but_ineffective_as_unknown_permission()
    {
        // Not removed from the catalog: still there, switched off. The role still carries it.
        var engine = Configured().RetirePermission(ProfileRead).Engine();

        var result = engine.GetEffectivePermissions(Of(Manager));

        Assert.Contains(ProfileRead, result.ConfiguredPermissions);
        Assert.DoesNotContain(ProfileRead, result.EffectivePermissions);
        Assert.Contains(result.IneffectivePermissions, entry => entry.PermissionKey == ProfileRead && entry.Reason == DecisionReasonCodes.UnknownPermission);
        Assert.Equal(DecisionReasonCodes.UnknownPermission, engine.Decide(Manager, OrgA, Hr, ProfileRead).Reason);
    }

    [Fact]
    public void Valueless_reaches_are_described_without_a_value_and_named_ones_with_it()
    {
        var result = HrScenario()
            .Assign("asg-manager", "grp-a-managers", "role-a-manager", Everyone, PersonRow(Finance1))
            .Assign("asg-self", "grp-a-self", "role-a-reader", SelfRow)
            .Engine().GetEffectivePermissions(Of(Manager));

        var manager = Assert.Single(result.Assignments);
        Assert.Equal([("EveryoneInOrganization", (string?)null), ("Person", Finance1)], manager.Scopes.Select(scope => (scope.Kind, scope.Value)));
    }

    [Fact]
    public void Assignments_are_listed_in_a_deterministic_order_with_their_permissions_sorted()
    {
        var result = HrScenario()
            .Group("grp-a-z", OrgA, Hr, Manager)
            .Assign("asg-z", "grp-a-z", "role-a-reader", Everyone)
            .Assign("asg-a", "grp-a-managers", "role-a-manager", Everyone)
            .Engine().GetEffectivePermissions(Of(Manager));

        Assert.Equal(["asg-a", "asg-z"], result.Assignments.Select(assignment => assignment.AssignmentId));
        Assert.Equal([EmployeeList, EmployeeRead, EmployeeUpdate, ProfileRead], result.Assignments[0].PermissionKeys);
    }

    // ---- where configured and effective part ways, by cause ----------------------------------------------------------------

    [Fact]
    public void Removing_the_assignment_removes_the_key_from_configured_as_well()
    {
        var result = Configured().RemoveAssignment("asg-manager").Engine().GetEffectivePermissions(Of(Manager));

        Assert.Equal([BrandReportRead], result.ConfiguredPermissions);
        Assert.Equal([BrandReportRead], result.EffectivePermissions);
    }

    [Fact]
    public void Removing_the_group_membership_removes_everything_configured()
    {
        var result = Configured().RemoveGroupMember("grp-a-managers", Manager).Engine().GetEffectivePermissions(Of(Manager));

        Assert.Equal(DecisionReasonCodes.Allowed, result.Reason);
        Assert.Empty(result.ConfiguredPermissions);
        Assert.Empty(result.Assignments);
    }

    [Fact]
    public void A_target_outside_the_reach_is_still_an_effective_key()
    {
        // Effective is target-independent by contract. The key reaches Finance; it is effective,
        // and an Engineering target is refused per target.
        var engine = Configured().Engine();

        Assert.Contains(EmployeeUpdate, engine.GetEffectivePermissions(Of(Manager)).EffectivePermissions);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Eng1).Reason);
    }

    [Fact]
    public void A_brand_withdrawn_from_the_organization_leaves_the_brand_key_without_a_reach()
    {
        var result = Configured().RemoveBrand(BrandA1).Engine().GetEffectivePermissions(Of(Manager));

        Assert.Contains(BrandReportRead, result.ConfiguredPermissions);
        Assert.DoesNotContain(BrandReportRead, result.EffectivePermissions);
        Assert.Contains(result.IneffectivePermissions, entry => entry.PermissionKey == BrandReportRead && entry.Reason == DecisionReasonCodes.NoScopeRow);
    }

    [Fact]
    public void The_summary_is_product_and_organization_specific()
    {
        var engine = Configured()
            .Member(Manager, OrgB).GroupMember("grp-b-managers", Manager)
            .Assign("asg-b-manager", "grp-b-managers", "role-b-manager", Everyone)
            .Engine();

        var inB = engine.GetEffectivePermissions(Of(Manager, OrgB));
        Assert.Equal([EmployeeList, EmployeeRead, EmployeeUpdate, ProfileRead], inB.ConfiguredPermissions);
        Assert.DoesNotContain(inB.Assignments, assignment => assignment.AssignmentId == "asg-manager");

        var otherProduct = engine.GetEffectivePermissions(Of(Manager, OrgA, "nope"));
        Assert.Equal(DecisionReasonCodes.UnknownProduct, otherProduct.Reason);
        Assert.Empty(otherProduct.ConfiguredPermissions);
    }
}
