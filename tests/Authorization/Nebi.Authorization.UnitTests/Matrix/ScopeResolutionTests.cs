using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.UnitTests.Builders;
using Nebi.Authorization.UnitTests.Engine;
using AmEntities = Nebi.AccessManagement.MockData.Domain.Entities;
using static Nebi.Authorization.UnitTests.Builders.Scenarios;

namespace Nebi.Authorization.UnitTests.Matrix;

/// <summary>
/// Collection scope resolution: the reach a user may exercise one permission over, as a product
/// service needs it to filter a listing.
/// </summary>
/// <remarks>
/// <para>
/// The contract has four outcomes and a listing must be able to tell them apart without reading
/// identifiers: Denied (nothing may be listed), Unscoped (the permission has no dimension),
/// Restricted (exactly the identifiers returned) and Unrestricted (an explicit wildcard row).
/// Every test here pins one of them, and the last group proves that the resolution agrees with
/// the per-target decision for every target it names.
/// </para>
/// <para>
/// Nothing may widen: a permission with no reach is refused rather than answered with the whole
/// organization, an unavailable brand is dropped, a dangling Person row names nobody.
/// </para>
/// </remarks>
public class ScopeResolutionTests
{
    private static ScopeResolutionInput Ask(string userId, string organizationId, string productId, string permissionKey) => new()
    {
        UserId = userId,
        OrganizationId = organizationId,
        ProductId = productId,
        PermissionKey = permissionKey
    };

    private static ScopeResolutionResult Resolve(AccessConfigurationBuilder builder, string userId, string organizationId, string productId, string permissionKey)
        => builder.Engine().ResolveScope(Ask(userId, organizationId, productId, permissionKey));

    // ---- the four kinds are unambiguous --------------------------------------------------------------------------

    [Fact]
    public void A_permission_without_a_dimension_resolves_as_unscoped()
    {
        var result = Resolve(HrScenario().Assign("asg-manager", "grp-a-managers", "role-a-manager"), Manager, OrgA, Hr, ProfileRead);

        Assert.True(result.Allowed);
        Assert.Equal(DecisionReasonCodes.Allowed, result.Reason);
        Assert.Equal(ResolvedScopeKinds.Unscoped, result.Scope!.Kind);
        Assert.Equal("None", result.Scope.Dimension);
        Assert.Empty(result.Scope.PersonIds);
        Assert.Empty(result.Scope.DirectoryGroupIds);
        Assert.Empty(result.Scope.BrandIds);
        Assert.False(result.Scope.EveryoneInOrganization);
        Assert.False(result.Scope.AllBrandsOfOrganization);
        Assert.Equal(["asg-manager"], result.Via);
    }

    [Fact]
    public void Named_rows_resolve_as_restricted_with_exactly_those_identifiers()
    {
        var builder = HrScenario().Assign("asg-update", "grp-a-managers", "role-a-updater", GroupRow(DgFinance), PersonRow(Eng1));

        var result = Resolve(builder, Manager, OrgA, Hr, EmployeeUpdate);

        Assert.True(result.Allowed);
        Assert.Equal(ResolvedScopeKinds.Restricted, result.Scope!.Kind);
        Assert.Equal("Person", result.Scope.Dimension);
        Assert.Equal([DgFinance], result.Scope.DirectoryGroupIds);
        Assert.Equal([Eng1], result.Scope.PersonIds);
        Assert.False(result.Scope.EveryoneInOrganization);
        Assert.Equal(["asg-update"], result.Via);
    }

    [Fact]
    public void An_everyone_row_resolves_as_unrestricted_and_still_reports_the_narrower_rows()
    {
        var builder = HrScenario().Assign("asg-update", "grp-a-managers", "role-a-updater", Everyone, GroupRow(DgFinance));

        var result = Resolve(builder, Manager, OrgA, Hr, EmployeeUpdate);

        Assert.True(result.Allowed);
        Assert.Equal(ResolvedScopeKinds.Unrestricted, result.Scope!.Kind);
        Assert.True(result.Scope.EveryoneInOrganization);
        Assert.Equal([DgFinance], result.Scope.DirectoryGroupIds);
    }

    [Fact]
    public void A_scoped_permission_with_no_reach_is_denied_not_widened()
    {
        // The permission is carried; no row of its dimension exists. The only safe answer to
        // "which rows" is "none", and that is a denial, never an empty Restricted and never the
        // whole organization.
        var result = Resolve(HrScenario().Assign("asg-update", "grp-a-managers", "role-a-updater"), Manager, OrgA, Hr, EmployeeUpdate);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, result.Reason);
        Assert.Null(result.Scope);
        Assert.Equal(["asg-update"], result.Via);
    }

    [Fact]
    public void No_assignment_carrying_the_permission_is_denied_with_no_grant()
    {
        var result = Resolve(HrScenario().Assign("asg-read", "grp-a-managers", "role-a-reader", Everyone), Manager, OrgA, Hr, EmployeeUpdate);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, result.Reason);
        Assert.Null(result.Scope);
        Assert.Empty(result.Via);
    }

    // ---- gates: the same as a decision -----------------------------------------------------------------------------

    public static TheoryData<string, string> ClosedGates => new()
    {
        { DecisionReasonCodes.UserDisabled, "user" },
        { DecisionReasonCodes.OrganizationDisabled, "organization" },
        { DecisionReasonCodes.OrganizationNotAMember, "membership" },
        { DecisionReasonCodes.ProductNotEnabledForOrganization, "enablement" }
    };

    [Theory]
    [MemberData(nameof(ClosedGates))]
    public void A_closed_context_gate_denies_the_resolution_with_the_decision_reason(string reason, string gate)
    {
        var tables = HrScenario().Assign("asg-update", "grp-a-managers", "role-a-updater", Everyone).Build();
        var disabled = AmEntities.EntityStatus.Disabled;

        tables = gate switch
        {
            "user" => tables with { Users = [.. tables.Users.Select(user => user.UserId == Manager ? user with { Status = disabled } : user)] },
            "organization" => tables with { Organizations = [.. tables.Organizations.Select(org => org.OrganizationId == OrgA ? org with { Status = disabled } : org)] },
            "membership" => tables with { OrganizationMemberships = [.. tables.OrganizationMemberships.Select(m => m.UserId == Manager ? m with { Status = disabled } : m)] },
            _ => tables with { OrganizationProducts = [.. tables.OrganizationProducts.Select(op => op.OrganizationId == OrgA ? op with { Status = disabled } : op)] }
        };

        var engine = TestEngine.Create(tables);
        var result = engine.ResolveScope(Ask(Manager, OrgA, Hr, EmployeeUpdate));

        Assert.False(result.Allowed);
        Assert.Equal(reason, result.Reason);
        Assert.Null(result.Scope);

        // The decision for any target agrees.
        Assert.Equal(reason, engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1).Reason);
    }

    [Fact]
    public void An_unknown_or_foreign_permission_is_denied_before_anything_is_collected()
    {
        var builder = HrScenario().Assign("asg-update", "grp-a-managers", "role-a-updater", Everyone);

        Assert.Equal(DecisionReasonCodes.UnknownPermission, Resolve(builder, Manager, OrgA, Hr, "hr.nothing").Reason);
        Assert.Equal(DecisionReasonCodes.PermissionProductMismatch, Resolve(builder.Product(Crm).Enable(OrgA, Crm), Manager, OrgA, Crm, EmployeeUpdate).Reason);
    }

    [Fact]
    public void A_user_with_no_membership_of_the_organization_is_denied()
    {
        var result = Resolve(HrScenario().Assign("asg-update", "grp-a-managers", "role-a-updater", Everyone), Outsider, OrgA, Hr, EmployeeUpdate);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.OrganizationNotAMember, result.Reason);
    }

    // ---- same-assignment invariant ---------------------------------------------------------------------------------

    [Fact]
    public void Only_rows_of_assignments_that_carry_the_permission_are_collected()
    {
        // Update reaches Finance on one assignment; read reaches Engineering on another. The
        // update listing must not show Engineering, however broadly read reaches.
        var builder = HrScenario()
            .Group("grp-a-readers", OrgA, Hr, Manager)
            .Assign("asg-update-finance", "grp-a-managers", "role-a-updater", GroupRow(DgFinance))
            .Assign("asg-read-everyone", "grp-a-readers", "role-a-reader", Everyone);

        var update = Resolve(builder, Manager, OrgA, Hr, EmployeeUpdate);
        var read = Resolve(builder, Manager, OrgA, Hr, EmployeeRead);

        Assert.Equal(ResolvedScopeKinds.Restricted, update.Scope!.Kind);
        Assert.False(update.Scope.EveryoneInOrganization);
        Assert.Equal([DgFinance], update.Scope.DirectoryGroupIds);
        Assert.Equal(["asg-update-finance"], update.Via);

        Assert.Equal(ResolvedScopeKinds.Unrestricted, read.Scope!.Kind);
        Assert.Equal(["asg-read-everyone"], read.Via);
    }

    [Fact]
    public void An_unscoped_update_cannot_borrow_the_reach_of_a_scoped_read_on_another_assignment()
    {
        var builder = HrScenario()
            .Group("grp-a-readers", OrgA, Hr, Manager)
            .Assign("asg-update-unscoped", "grp-a-managers", "role-a-updater")
            .Assign("asg-read-finance", "grp-a-readers", "role-a-reader", GroupRow(DgFinance));

        var update = Resolve(builder, Manager, OrgA, Hr, EmployeeUpdate);

        Assert.False(update.Allowed);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, update.Reason);
        Assert.Equal(["asg-update-unscoped"], update.Via);
    }

    [Fact]
    public void Two_carrying_assignments_are_merged_and_both_named_in_a_fixed_order()
    {
        var builder = HrScenario()
            .Group("grp-a-readers", OrgA, Hr, Manager)
            .Assign("asg-b", "grp-a-readers", "role-a-updater", PersonRow(Sales1))
            .Assign("asg-a", "grp-a-managers", "role-a-updater", GroupRow(DgFinance));

        var result = Resolve(builder, Manager, OrgA, Hr, EmployeeUpdate);

        Assert.Equal(["asg-a", "asg-b"], result.Via);
        Assert.Equal([DgFinance], result.Scope!.DirectoryGroupIds);
        Assert.Equal([Sales1], result.Scope.PersonIds);

        // Row order never shows.
        var reversed = TestEngine.Create(builder.BuildReversed()).ResolveScope(Ask(Manager, OrgA, Hr, EmployeeUpdate));
        Assert.Equal(result.Via, reversed.Via);
        Assert.Equal(result.Scope.Kind, reversed.Scope!.Kind);
        Assert.Equal(result.Scope.DirectoryGroupIds, reversed.Scope.DirectoryGroupIds);
        Assert.Equal(result.Scope.PersonIds, reversed.Scope.PersonIds);
    }

    [Fact]
    public void A_carrying_assignment_without_rows_of_the_dimension_is_not_named_as_contributing()
    {
        var builder = HrScenario()
            .Group("grp-a-readers", OrgA, Hr, Manager)
            .Assign("asg-rows", "grp-a-managers", "role-a-updater", GroupRow(DgFinance))
            .Assign("asg-bare", "grp-a-readers", "role-a-updater");

        var result = Resolve(builder, Manager, OrgA, Hr, EmployeeUpdate);

        Assert.True(result.Allowed);
        Assert.Equal(["asg-rows"], result.Via);
    }

    // ---- person dimension: Self ------------------------------------------------------------------------------------
    // (A row naming a record, group or brand that does not exist is refused by the configuration
    // validator before it is ever stored, so there is no dangling row to resolve.)

    [Fact]
    public void A_self_row_resolves_to_the_callers_own_records_and_to_nothing_for_a_caller_without_one()
    {
        var builder = HrScenario()
            .Assign("asg-self", "grp-a-self", "role-a-updater", SelfRow)
            .Assign("asg-manager-self", "grp-a-managers", "role-a-updater", SelfRow);

        var self = Resolve(builder, Self, OrgA, Hr, EmployeeUpdate);
        var manager = Resolve(builder, Manager, OrgA, Hr, EmployeeUpdate);

        Assert.Equal([SelfRecord], self.Scope!.PersonIds);
        Assert.True(manager.Allowed);
        Assert.Empty(manager.Scope!.PersonIds);
    }

    // ---- brand dimension: availability -----------------------------------------------------------------------------

    [Fact]
    public void Explicit_brand_rows_resolve_as_restricted_over_the_available_brands_only()
    {
        var builder = Brands()
            .Assign("asg-egofi", "grp-a-egofi", "role-a-egofi-reader", BrandRow(Brand1), BrandRow(Brand2), BrandRow(Brand3))
            .DisableBrand(Brand2)
            .BrandInProduct(Brand3, EgoFi, active: false);

        var result = Resolve(builder, Merchant, OrgA, EgoFi, EgoFiRead);

        Assert.Equal(ResolvedScopeKinds.Restricted, result.Scope!.Kind);
        Assert.Equal("Brand", result.Scope.Dimension);
        Assert.Equal([Brand1], result.Scope.BrandIds);
        Assert.False(result.Scope.AllBrandsOfOrganization);
    }

    [Fact]
    public void All_brands_resolves_as_unrestricted_and_spells_out_the_brands_available_now()
    {
        var builder = Brands().Assign("asg-all", "grp-a-egofi", "role-a-egofi-reader", AllBrands);

        var before = Resolve(builder, Merchant, OrgA, EgoFi, EgoFiRead);
        Assert.Equal(ResolvedScopeKinds.Unrestricted, before.Scope!.Kind);
        Assert.True(before.Scope.AllBrandsOfOrganization);
        Assert.Equal([Brand1, Brand2, Brand3], before.Scope.BrandIds);

        // A brand created later, and given to the product, is in reach the next time anybody asks;
        // one given only to another product is not.
        var after = Resolve(builder.Brand("brand-4", OrgA, EgoFi).Brand("brand-5", OrgA, Tikito), Merchant, OrgA, EgoFi, EgoFiRead);
        Assert.Equal([Brand1, Brand2, Brand3, "brand-4"], after.Scope!.BrandIds);

        // Brand B1 belongs to the other organization and is never listed.
        Assert.DoesNotContain(BrandB1, after.Scope.BrandIds);
    }

    [Fact]
    public void A_brand_reach_whose_only_brand_is_unavailable_is_restricted_over_nothing_not_denied()
    {
        // The row exists: the administrator configured a reach. That it currently reaches nothing
        // is a platform state, and reported as an empty Restricted so the listing shows nothing
        // while the configuration is visibly intact.
        var builder = Brands().Assign("asg-egofi", "grp-a-egofi", "role-a-egofi-reader", BrandRow(Brand1)).DisableBrand(Brand1);

        var result = Resolve(builder, Merchant, OrgA, EgoFi, EgoFiRead);

        Assert.True(result.Allowed);
        Assert.Equal(ResolvedScopeKinds.Restricted, result.Scope!.Kind);
        Assert.Empty(result.Scope.BrandIds);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, builder.Engine().Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Reason);
    }

    [Fact]
    public void Brand_resolution_is_per_product_a_brand_switched_off_in_one_product_stays_in_the_other()
    {
        var builder = Brands()
            .Assign("asg-egofi", "grp-a-egofi", "role-a-egofi-reader", BrandRow(Brand1))
            .Assign("asg-tikito", "grp-a-tikito", "role-a-tikito-reader", BrandRow(Brand1))
            .BrandInProduct(Brand1, EgoFi, active: false);

        Assert.Empty(Resolve(builder, Merchant, OrgA, EgoFi, EgoFiRead).Scope!.BrandIds);
        Assert.Equal([Brand1], Resolve(builder, Merchant, OrgA, Tikito, TikitoRead).Scope!.BrandIds);
    }

    // ---- agreement with the per-target decision ----------------------------------------------------------------------

    public static TheoryData<string, string[]> PersonReaches => new()
    {
        { "group", new[] { "group" } },
        { "person", new[] { "person" } },
        { "self", new[] { "self" } },
        { "everyone", new[] { "everyone" } },
        { "mixed", new[] { "group", "person" } },
        { "none", Array.Empty<string>() }
    };

    [Theory]
    [MemberData(nameof(PersonReaches))]
    public void Every_person_the_resolution_names_is_allowed_by_the_decision_and_every_other_is_not(string _, string[] rows)
    {
        var scopes = rows.Select(row => row switch
        {
            "group" => GroupRow(DgFinance),
            "person" => PersonRow(Eng1),
            "self" => SelfRow,
            "everyone" => Everyone,
            _ => throw new ArgumentOutOfRangeException(nameof(rows))
        }).ToArray();

        var builder = HrScenario().Assign("asg-self", "grp-a-self", "role-a-updater", scopes);
        var engine = builder.Engine();
        var tables = builder.Build();

        var resolution = engine.ResolveScope(Ask(Self, OrgA, Hr, EmployeeUpdate));

        foreach (var employee in tables.Employees.Where(employee => employee.OrganizationId == OrgA))
        {
            var decision = engine.Person(Self, OrgA, Hr, EmployeeUpdate, employee.EmployeeId);

            var inReach = resolution.Allowed && (
                resolution.Scope!.EveryoneInOrganization ||
                resolution.Scope.PersonIds.Contains(employee.EmployeeId) ||
                resolution.Scope.DirectoryGroupIds.Any(group => tables.DirectoryGroupMembers.Any(member => member.DirectoryGroupId == group && member.EmployeeId == employee.EmployeeId)));

            Assert.Equal(inReach, decision.Allowed);
        }

        if (!resolution.Allowed)
        {
            Assert.Equal(DecisionReasonCodes.NoScopeRow, resolution.Reason);
            Assert.Equal(DecisionReasonCodes.NoScopeRow, engine.Person(Self, OrgA, Hr, EmployeeUpdate, Finance1).Reason);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Every_brand_the_resolution_lists_is_allowed_by_the_decision_and_every_other_is_not(bool wildcard)
    {
        var builder = wildcard
            ? Brands().Assign("asg-egofi", "grp-a-egofi", "role-a-egofi-reader", AllBrands)
            : Brands().Assign("asg-egofi", "grp-a-egofi", "role-a-egofi-reader", BrandRow(Brand1), BrandRow(Brand3));

        builder = builder.Brand("brand-4", OrgA, EgoFi).DisableBrand(Brand3).BrandInProduct(Brand1, EgoFi, active: false);
        var engine = builder.Engine();

        var resolution = engine.ResolveScope(Ask(Merchant, OrgA, EgoFi, EgoFiRead));
        Assert.True(resolution.Allowed);

        foreach (var brand in builder.Build().Brands)
        {
            var decision = engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, brand.BrandId);

            Assert.Equal(resolution.Scope!.BrandIds.Contains(brand.BrandId), decision.Allowed);
        }
    }

    [Fact]
    public void Resolution_reads_the_configuration_at_the_time_of_asking()
    {
        var builder = HrScenario().Assign("asg-update", "grp-a-managers", "role-a-updater", GroupRow(DgFinance));

        Assert.Equal([DgFinance], Resolve(builder, Manager, OrgA, Hr, EmployeeUpdate).Scope!.DirectoryGroupIds);

        // The reach is widened, then the role loses the permission: each change shows on the next ask.
        Assert.Equal([DgFinance, DgSales], Resolve(builder.Scope("asg-update", ScopeKind.DirectoryGroup, DgSales), Manager, OrgA, Hr, EmployeeUpdate).Scope!.DirectoryGroupIds);
        Assert.Equal(DecisionReasonCodes.NoGrant, Resolve(builder.RemoveRolePermission("role-a-updater", EmployeeUpdate), Manager, OrgA, Hr, EmployeeUpdate).Reason);
    }
}
