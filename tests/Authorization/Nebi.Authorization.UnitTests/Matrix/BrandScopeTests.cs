using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.UnitTests.Builders;
using static Nebi.Authorization.UnitTests.Builders.Scenarios;

namespace Nebi.Authorization.UnitTests.Matrix;

/// <summary>
/// The Brand dimension, over products that exist only in these tests.
/// </summary>
/// <remarks>
/// <para>
/// EgoFi, Tikito and Unbox have no production module. The engine is generic: a product is a row,
/// a permission declares its dimension, a brand belongs to an organization, and a reach is a
/// Brand row or an AllBrandsOfOrganization row on the assignment that carries the permission.
/// That is what is verified here — the generic engine over synthetic products. Whether a real
/// EgoFi module would configure it this way is a separate, untested question.
/// </para>
/// <para>
/// Brands carry no status and no product link in the model; "disabled brand" and "brand active
/// for one product" are therefore not states the engine can be asked about. Those are reported
/// as business decisions rather than invented here.
/// </para>
/// </remarks>
public class BrandScopeTests
{
    // ---- one organization, three brands, two products, one user ------------------------------------------

    private static AccessConfigurationBuilder EgoFiAndTikito() => Brands()
        .Assign("asg-egofi", "grp-a-egofi", "role-a-egofi-reader", BrandRow(Brand1), BrandRow(Brand2))
        .Assign("asg-tikito", "grp-a-tikito", "role-a-tikito-reader", BrandRow(Brand2));

    [Theory]
    [InlineData(EgoFi, EgoFiRead, Brand1, true)]
    [InlineData(EgoFi, EgoFiRead, Brand2, true)]
    [InlineData(EgoFi, EgoFiRead, Brand3, false)]
    [InlineData(Tikito, TikitoRead, Brand1, false)]
    [InlineData(Tikito, TikitoRead, Brand2, true)]
    [InlineData(Tikito, TikitoRead, Brand3, false)]
    public void Each_product_manages_its_own_brand_reach(string product, string permission, string brand, bool allowed)
    {
        var result = EgoFiAndTikito().Engine().Brand(Merchant, OrgA, product, permission, brand);

        Assert.Equal(allowed, result.Allowed);
        Assert.Equal(allowed ? DecisionReasonCodes.Allowed : DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    [Fact]
    public void A_single_brand_reach_reaches_that_brand_only()
    {
        var engine = Brands().Assign("asg-egofi", "grp-a-egofi", "role-a-egofi-reader", BrandRow(Brand1)).Engine();

        Assert.True(engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand2).Reason);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand3).Reason);
    }

    [Theory]
    [InlineData(null, DecisionReasonCodes.TargetMissing)]
    [InlineData("", DecisionReasonCodes.TargetMissing)]
    [InlineData("brand-nowhere", DecisionReasonCodes.TargetMissing)]
    public void A_missing_or_unknown_brand_is_a_missing_target(string? brand, string reason)
        => Assert.Equal(reason, EgoFiAndTikito().Engine().Decide(Merchant, OrgA, EgoFi, EgoFiRead, "Brand", brand).Reason);

    [Fact]
    public void A_brand_of_another_organization_is_outside_scope()
    {
        var result = EgoFiAndTikito().Engine().Brand(Merchant, OrgA, EgoFi, EgoFiRead, BrandB1);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    [Fact]
    public void A_brand_reached_in_one_product_is_not_reached_in_another_product()
    {
        // Brand 1 is reached in EgoFi only. Asked under Tikito it is outside Tikito's reach, and
        // Unbox, with no assignment at all, has no grant.
        var engine = EgoFiAndTikito().Engine();

        Assert.True(engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Merchant, OrgA, Tikito, TikitoRead, Brand1).Reason);
        Assert.Equal(DecisionReasonCodes.NoGrant, engine.Brand(Merchant, OrgA, Unbox, UnboxRead, Brand1).Reason);
    }

    [Fact]
    public void A_brand_reach_cannot_be_spent_under_another_products_permission_key()
    {
        var result = EgoFiAndTikito().Engine().Brand(Merchant, OrgA, EgoFi, TikitoRead, Brand2);

        Assert.Equal(DecisionReasonCodes.PermissionProductMismatch, result.Reason);
    }

    [Fact]
    public void A_brand_linked_to_several_products_is_decided_per_product()
    {
        // Brand 2 is reached by both EgoFi and Tikito; each product's decision stands on its own.
        var engine = EgoFiAndTikito().Engine();

        var egofi = engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand2);
        var tikito = engine.Brand(Merchant, OrgA, Tikito, TikitoRead, Brand2);

        Assert.True(egofi.Allowed);
        Assert.Equal(["asg-egofi"], egofi.Via);
        Assert.True(tikito.Allowed);
        Assert.Equal(["asg-tikito"], tikito.Via);
    }

    [Fact]
    public void Disabling_the_product_for_the_organization_denies_every_brand_and_leaves_the_other_product_alone()
    {
        var engine = EgoFiAndTikito().RemoveEnablement(OrgA, EgoFi).Enable(OrgA, EgoFi, active: false).Engine();

        Assert.Equal(DecisionReasonCodes.ProductNotEnabledForOrganization, engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Reason);
        Assert.True(engine.Brand(Merchant, OrgA, Tikito, TikitoRead, Brand2).Allowed);
    }

    [Fact]
    public void A_disabled_organization_or_membership_denies_every_brand()
    {
        var tables = EgoFiAndTikito().Build();

        var organizationOff = Engine.TestEngine.Create(tables with
        {
            Organizations = [.. tables.Organizations.Select(organization =>
                organization.OrganizationId == OrgA ? organization with { Status = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus.Disabled } : organization)]
        });
        Assert.Equal(DecisionReasonCodes.OrganizationDisabled, organizationOff.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Reason);

        var membershipOff = Engine.TestEngine.Create(tables with
        {
            OrganizationMemberships = [.. tables.OrganizationMemberships.Select(membership =>
                membership.OrganizationId == OrgA ? membership with { Status = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus.Disabled } : membership)]
        });
        Assert.Equal(DecisionReasonCodes.OrganizationNotAMember, membershipOff.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Reason);
    }

    [Fact]
    public void Removing_the_brand_reach_leaves_the_permission_with_no_reach()
    {
        var engine = Brands()
            .Assign("asg-egofi", "grp-a-egofi", "role-a-egofi-reader", BrandRow(Brand1))
            .RemoveScopes("asg-egofi")
            .Engine();

        var result = engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, result.Reason);
    }

    [Fact]
    public void Removing_the_brand_assignment_revokes_the_permission()
    {
        var engine = EgoFiAndTikito().RemoveAssignment("asg-egofi").Engine();

        Assert.Equal(DecisionReasonCodes.NoGrant, engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Reason);
        Assert.True(engine.Brand(Merchant, OrgA, Tikito, TikitoRead, Brand2).Allowed);
    }

    // ---- the critical scenario: a brand created after the assignment ------------------------------------------

    [Fact]
    public void An_explicit_brand_reach_does_not_expand_when_a_new_brand_is_created()
    {
        var builder = Brands().Assign("asg-egofi", "grp-a-egofi", "role-a-egofi-reader", BrandRow(Brand1), BrandRow(Brand2));
        var before = builder.Engine();

        Assert.True(before.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Allowed);
        Assert.True(before.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand2).Allowed);

        // Brand 4 is created later and given to EgoFi at once. Nothing was configured for it.
        var after = builder.Brand("brand-4", OrgA, EgoFi).Engine();

        Assert.True(after.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Allowed);
        Assert.True(after.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand2).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, after.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand3).Reason);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, after.Brand(Merchant, OrgA, EgoFi, EgoFiRead, "brand-4").Reason);
    }

    [Fact]
    public void The_same_permission_with_different_brand_reaches_on_two_assignments_reaches_the_union()
    {
        var engine = Brands()
            .Assign("asg-one", "grp-a-egofi", "role-a-egofi-reader", BrandRow(Brand1))
            .Assign("asg-two", "grp-a-egofi-2", "role-a-egofi-reader", BrandRow(Brand3))
            .Engine();

        Assert.Equal(["asg-one"], engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Via);
        Assert.Equal(["asg-two"], engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand3).Via);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand2).Reason);
    }

    [Fact]
    public void Different_permissions_with_different_brand_reaches_stay_apart()
    {
        var engine = Brands()
            .Assign("asg-read", "grp-a-egofi", "role-a-egofi-reader", BrandRow(Brand1))
            .Role("role-a-egofi-updater", OrgA, EgoFi, EgoFiUpdate)
            .Assign("asg-update", "grp-a-egofi-2", "role-a-egofi-updater", BrandRow(Brand2))
            .Engine();

        Assert.True(engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Allowed);
        Assert.True(engine.Brand(Merchant, OrgA, EgoFi, EgoFiUpdate, Brand2).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand2).Reason);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Merchant, OrgA, EgoFi, EgoFiUpdate, Brand1).Reason);
    }

    [Fact]
    public void Overlapping_and_disjoint_brand_reaches_across_assignments_add_up_without_leaking()
    {
        var engine = Brands()
            .Assign("asg-one", "grp-a-egofi", "role-a-egofi-editor", BrandRow(Brand1), BrandRow(Brand2))
            .Assign("asg-two", "grp-a-egofi-2", "role-a-egofi-reader", BrandRow(Brand2), BrandRow(Brand3))
            .Engine();

        // Read: union of both. Update: only the editor assignment's reach.
        Assert.True(engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Allowed);
        Assert.True(engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand2).Allowed);
        Assert.True(engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand3).Allowed);
        Assert.True(engine.Brand(Merchant, OrgA, EgoFi, EgoFiUpdate, Brand1).Allowed);
        Assert.True(engine.Brand(Merchant, OrgA, EgoFi, EgoFiUpdate, Brand2).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Merchant, OrgA, EgoFi, EgoFiUpdate, Brand3).Reason);
    }

    [Fact]
    public void A_brand_target_under_a_person_permission_is_a_missing_target()
    {
        var result = HrScenario().Assign("asg-update", "grp-a-managers", "role-a-updater", Everyone)
            .Engine().Decide(Manager, OrgA, Hr, EmployeeUpdate, "Brand", BrandA1);

        Assert.Equal(DecisionReasonCodes.TargetMissing, result.Reason);
    }

    [Fact]
    public void A_person_target_under_a_brand_permission_is_a_missing_target()
    {
        var result = HrScenario().Assign("asg-brand", "grp-a-managers", "role-a-brand", AllBrands)
            .Engine().Decide(Manager, OrgA, Hr, BrandReportRead, "Person", Finance1);

        Assert.Equal(DecisionReasonCodes.TargetMissing, result.Reason);
    }

    // ---- AllBrandsOfOrganization -------------------------------------------------------------------------------

    private static AccessConfigurationBuilder AllBrandsRead() => Brands().Assign("asg-all", "grp-a-egofi", "role-a-egofi-reader", AllBrands);

    [Fact]
    public void No_brand_reach_at_all_means_no_scope_row()
    {
        var result = Brands().Assign("asg-none", "grp-a-egofi", "role-a-egofi-reader").Engine().Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1);

        Assert.Equal(DecisionReasonCodes.NoScopeRow, result.Reason);
        Assert.Equal(["asg-none"], result.Via);
    }

    [Theory]
    [InlineData(Brand1)]
    [InlineData(Brand2)]
    [InlineData(Brand3)]
    public void An_explicit_all_brands_reach_reaches_every_brand_of_the_organization(string brand)
    {
        var result = AllBrandsRead().Engine().Brand(Merchant, OrgA, EgoFi, EgoFiRead, brand);

        Assert.True(result.Allowed);
        Assert.Equal(["asg-all"], result.Via);
    }

    [Fact]
    public void All_brands_reaches_a_brand_created_afterwards()
    {
        // This is the one reach that is explicitly "every brand of the organization", configured
        // as such by an administrator. A brand created later is a brand of the organization.
        var result = AllBrandsRead().Brand("brand-4", OrgA, EgoFi).Engine().Brand(Merchant, OrgA, EgoFi, EgoFiRead, "brand-4");

        Assert.True(result.Allowed);
    }

    [Fact]
    public void All_brands_does_not_reach_a_brand_the_product_was_not_given()
    {
        // Brand 4 exists in org-a and is active; nobody gave it to EgoFi. The wildcard is over the
        // brands EgoFi has in the organization, not over the organization's brands.
        var result = AllBrandsRead().Brand("brand-4", OrgA, Tikito).Engine().Brand(Merchant, OrgA, EgoFi, EgoFiRead, "brand-4");

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, result.Reason);
    }

    [Fact]
    public void A_disabled_brand_is_unavailable_through_every_reach()
    {
        var explicitRow = Brands().Assign("asg-explicit", "grp-a-egofi", "role-a-egofi-reader", BrandRow(Brand1)).DisableBrand(Brand1).Engine();
        var wildcard = AllBrandsRead().DisableBrand(Brand1).Engine();

        Assert.Equal(DecisionReasonCodes.TargetUnavailable, explicitRow.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Reason);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, wildcard.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Reason);

        // The other brands are untouched.
        Assert.True(wildcard.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand2).Allowed);
    }

    [Fact]
    public void A_brand_switched_off_for_one_product_stays_reachable_in_another()
    {
        var engine = Brands()
            .Assign("asg-egofi", "grp-a-egofi", "role-a-egofi-reader", BrandRow(Brand1))
            .Assign("asg-tikito", "grp-a-tikito", "role-a-tikito-reader", BrandRow(Brand1))
            .BrandInProduct(Brand1, EgoFi, active: false)
            .Engine();

        Assert.Equal(DecisionReasonCodes.TargetUnavailable, engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Reason);
        Assert.True(engine.Brand(Merchant, OrgA, Tikito, TikitoRead, Brand1).Allowed);
    }

    [Fact]
    public void Enabling_a_brand_again_restores_only_what_is_still_configured()
    {
        // The engine decides over the rows it is given. The platform operation that disables a
        // brand revokes the explicit rows naming it; here the rows are kept, to show that the
        // availability check alone is what denied, and that it alone is what returns.
        var builder = AllBrandsRead().DisableBrand(Brand1);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, builder.Engine().Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Reason);

        Assert.True(builder.EnableBrand(Brand1).Engine().Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Allowed);
    }

    [Fact]
    public void A_brand_of_the_organization_not_given_to_the_product_is_unavailable_not_outside()
    {
        // Distinct reasons for distinct remedies: outside-scope is fixed by a scope change,
        // unavailable by a platform operation.
        var engine = Brands()
            .Brand("brand-unbox-only", OrgA, Unbox)
            .Assign("asg-egofi", "grp-a-egofi", "role-a-egofi-reader", BrandRow(Brand1))
            .Engine();

        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand2).Reason);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, "brand-unbox-only").Reason);
    }

    [Fact]
    public void All_brands_is_never_implied_by_naming_every_brand_individually()
    {
        // Naming Brand 1, 2 and 3 explicitly is not the same reach as AllBrandsOfOrganization:
        // the brand created afterwards tells them apart.
        var explicitRows = Brands()
            .Assign("asg-explicit", "grp-a-egofi", "role-a-egofi-reader", BrandRow(Brand1), BrandRow(Brand2), BrandRow(Brand3))
            .Brand("brand-4", OrgA, EgoFi)
            .Engine();

        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, explicitRows.Brand(Merchant, OrgA, EgoFi, EgoFiRead, "brand-4").Reason);
    }

    [Fact]
    public void All_brands_does_not_cross_the_organization_nor_the_product()
    {
        var engine = AllBrandsRead().Engine();

        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, BrandB1).Reason);
        Assert.Equal(DecisionReasonCodes.NoGrant, engine.Brand(Merchant, OrgA, Tikito, TikitoRead, Brand1).Reason);
        Assert.Equal(DecisionReasonCodes.NoGrant, engine.Brand(Merchant, OrgB, Tikito, TikitoRead, BrandB1).Reason);
    }

    [Fact]
    public void Removing_the_all_brands_row_leaves_the_permission_with_no_reach()
    {
        var result = AllBrandsRead().RemoveScope("asg-all", ScopeKind.AllBrandsOfOrganization, null)
            .Engine().Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1);

        Assert.Equal(DecisionReasonCodes.NoScopeRow, result.Reason);
    }

    [Fact]
    public void A_brand_withdrawn_from_the_organization_is_a_missing_target_under_either_reach()
    {
        // The model has no brand status: a brand is withdrawn by removing it. Under an explicit
        // reach the row goes with it; under AllBrands nothing remains to be reached.
        var explicitRows = Brands().Assign("asg-explicit", "grp-a-egofi", "role-a-egofi-reader", BrandRow(Brand1)).RemoveBrand(Brand1).Engine();
        var all = AllBrandsRead().RemoveBrand(Brand1).Engine();

        Assert.Equal(DecisionReasonCodes.TargetMissing, explicitRows.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Reason);
        Assert.Equal(DecisionReasonCodes.TargetMissing, all.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Reason);
    }

    [Fact]
    public void Disabling_and_re_enabling_the_organizations_product_restores_exactly_the_configured_brand_reach()
    {
        var builder = AllBrandsRead();
        var disabled = builder.RemoveEnablement(OrgA, EgoFi).Enable(OrgA, EgoFi, active: false).Engine();
        Assert.Equal(DecisionReasonCodes.ProductNotEnabledForOrganization, disabled.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Reason);

        var restored = builder.RemoveEnablement(OrgA, EgoFi).Enable(OrgA, EgoFi).Engine();
        Assert.True(restored.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, restored.Brand(Merchant, OrgA, EgoFi, EgoFiRead, BrandB1).Reason);
    }

    [Fact]
    public void All_brands_on_a_tikito_assignment_in_org_b_reaches_org_b_brands_only()
    {
        var engine = Brands().Assign("asg-b", "grp-b-tikito", "role-b-tikito-reader", AllBrands).Engine();

        Assert.True(engine.Brand(Merchant, OrgB, Tikito, TikitoRead, BrandB1).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Merchant, OrgB, Tikito, TikitoRead, Brand1).Reason);
        Assert.Equal(DecisionReasonCodes.NoGrant, engine.Brand(Merchant, OrgA, Tikito, TikitoRead, Brand1).Reason);
    }
}
