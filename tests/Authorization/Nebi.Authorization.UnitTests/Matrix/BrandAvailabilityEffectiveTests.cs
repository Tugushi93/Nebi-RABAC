using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.UnitTests.Builders;
using static Nebi.Authorization.UnitTests.Builders.Scenarios;

namespace Nebi.Authorization.UnitTests.Matrix;

/// <summary>
/// Configured versus effective for a Brand key when the platform has disabled a brand or
/// withdrawn it from the product (requirement 17, "Disabled Brand").
/// </summary>
/// <remarks>
/// <para>
/// Regression suite for the 2026-12-25 correction. Before it, the summary counted a Brand row as a
/// reach whenever the brand merely existed, so a key whose only brand was disabled or withdrawn
/// was listed as <em>effective</em> while every decision on it was refused as
/// <c>target_unavailable</c>. Effective must mean "usable right now": the three answers of the
/// engine — decision, collection resolution and administrative summary — are checked together.
/// </para>
/// </remarks>
public class BrandAvailabilityEffectiveTests
{
    private static EffectivePermissionsInput Of(string userId, string product, string organizationId = OrgA)
        => new() { UserId = userId, OrganizationId = organizationId, ProductId = product };

    private static ScopeResolutionInput Collection(string userId, string product, string key, string organizationId = OrgA)
        => new() { UserId = userId, OrganizationId = organizationId, ProductId = product, PermissionKey = key };

    /// <summary>The merchant updates Tikito customers over Brand 1 only.</summary>
    private static AccessConfigurationBuilder OneBrand() => Brands()
        .Assign("asg-tikito", "grp-a-tikito", "role-a-tikito-editor", BrandRow(Brand1));

    private static AccessConfigurationBuilder TwoBrands() => Brands()
        .Assign("asg-tikito", "grp-a-tikito", "role-a-tikito-editor", BrandRow(Brand1), BrandRow(Brand2));

    private static AccessConfigurationBuilder Wildcard() => Brands()
        .Assign("asg-tikito", "grp-a-tikito", "role-a-tikito-editor", AllBrands);

    private static IneffectivePermission Ineffective(EffectivePermissionsResult result, string key)
        => Assert.Single(result.IneffectivePermissions, entry => entry.PermissionKey == key);

    // ---- a disabled brand ----------------------------------------------------------------------------

    [Fact]
    public void A_key_whose_only_brand_is_disabled_is_configured_but_not_effective_as_target_unavailable()
    {
        var engine = OneBrand().DisableBrand(Brand1).Engine();

        var summary = engine.GetEffectivePermissions(Of(Merchant, Tikito));

        Assert.Equal(DecisionReasonCodes.Allowed, summary.Reason);
        Assert.Equal([TikitoRead, TikitoUpdate], summary.ConfiguredPermissions);
        Assert.Empty(summary.EffectivePermissions);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, Ineffective(summary, TikitoRead).Reason);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, Ineffective(summary, TikitoUpdate).Reason);

        // The decision says the same thing for the brand itself, and the listing names nothing.
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, engine.Brand(Merchant, OrgA, Tikito, TikitoUpdate, Brand1).Reason);
        var listing = engine.ResolveScope(Collection(Merchant, Tikito, TikitoRead));
        Assert.True(listing.Allowed);
        Assert.Equal(ResolvedScopeKinds.Restricted, listing.Scope!.Kind);
        Assert.Empty(listing.Scope.BrandIds);
    }

    [Fact]
    public void Enabling_the_brand_again_makes_the_key_effective_again_with_nothing_regranted()
    {
        var engine = OneBrand().DisableBrand(Brand1).EnableBrand(Brand1).Engine();

        var summary = engine.GetEffectivePermissions(Of(Merchant, Tikito));

        Assert.Equal(summary.ConfiguredPermissions, summary.EffectivePermissions);
        Assert.Empty(summary.IneffectivePermissions);
        Assert.True(engine.Brand(Merchant, OrgA, Tikito, TikitoUpdate, Brand1).Allowed);
    }

    [Fact]
    public void One_disabled_brand_among_two_leaves_the_key_effective_through_the_other()
    {
        var engine = TwoBrands().DisableBrand(Brand2).Engine();

        var summary = engine.GetEffectivePermissions(Of(Merchant, Tikito));

        Assert.Equal([TikitoRead, TikitoUpdate], summary.EffectivePermissions);
        Assert.Empty(summary.IneffectivePermissions);
        Assert.True(engine.Brand(Merchant, OrgA, Tikito, TikitoUpdate, Brand1).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, engine.Brand(Merchant, OrgA, Tikito, TikitoUpdate, Brand2).Reason);
        Assert.Equal([Brand1], engine.ResolveScope(Collection(Merchant, Tikito, TikitoUpdate)).Scope!.BrandIds);
    }

    // ---- a brand withdrawn from the product ------------------------------------------------------------

    [Fact]
    public void A_key_whose_only_brand_was_withdrawn_from_the_product_is_not_effective_and_stays_effective_elsewhere()
    {
        var engine = OneBrand()
            .Assign("asg-egofi", "grp-a-egofi", "role-a-egofi-reader", BrandRow(Brand1))
            .BrandInProduct(Brand1, Tikito, active: false)
            .Engine();

        var tikito = engine.GetEffectivePermissions(Of(Merchant, Tikito));
        Assert.Empty(tikito.EffectivePermissions);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, Ineffective(tikito, TikitoUpdate).Reason);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, engine.Brand(Merchant, OrgA, Tikito, TikitoUpdate, Brand1).Reason);

        // The same brand, the same organization, another product: untouched.
        var egofi = engine.GetEffectivePermissions(Of(Merchant, EgoFi));
        Assert.Equal([EgoFiRead], egofi.EffectivePermissions);
        Assert.True(engine.Brand(Merchant, OrgA, EgoFi, EgoFiRead, Brand1).Allowed);
    }

    [Fact]
    public void Giving_the_brand_back_to_the_product_restores_the_configured_reach()
    {
        var engine = OneBrand().BrandInProduct(Brand1, Tikito, active: false).BrandInProduct(Brand1, Tikito).Engine();

        Assert.Equal([TikitoRead, TikitoUpdate], engine.GetEffectivePermissions(Of(Merchant, Tikito)).EffectivePermissions);
        Assert.True(engine.Brand(Merchant, OrgA, Tikito, TikitoRead, Brand1).Allowed);
    }

    // ---- the wildcard ----------------------------------------------------------------------------------

    [Fact]
    public void The_wildcard_is_effective_while_at_least_one_brand_is_available_and_not_when_none_is()
    {
        var withBrands = Wildcard().Engine().GetEffectivePermissions(Of(Merchant, Tikito));
        Assert.Equal([TikitoRead, TikitoUpdate], withBrands.EffectivePermissions);

        var none = Wildcard()
            .BrandInProduct(Brand1, Tikito, active: false)
            .BrandInProduct(Brand2, Tikito, active: false)
            .DisableBrand(Brand3)
            .Engine();

        var summary = none.GetEffectivePermissions(Of(Merchant, Tikito));
        Assert.Empty(summary.EffectivePermissions);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, Ineffective(summary, TikitoRead).Reason);

        // Restricted over nothing, never unrestricted; every brand refused as unavailable.
        var listing = none.ResolveScope(Collection(Merchant, Tikito, TikitoRead));
        Assert.Equal(ResolvedScopeKinds.Restricted, listing.Scope!.Kind);
        Assert.Empty(listing.Scope.BrandIds);
        Assert.True(listing.Scope.AllBrandsOfOrganization);
        foreach (var brand in new[] { Brand1, Brand2, Brand3 })
        {
            Assert.Equal(DecisionReasonCodes.TargetUnavailable, none.Brand(Merchant, OrgA, Tikito, TikitoRead, brand).Reason);
        }
    }

    // ---- unavailable is told apart from never configured and from dangling ---------------------------

    [Fact]
    public void No_brand_row_at_all_is_still_no_scope_row_not_unavailable()
    {
        var summary = Brands()
            .Assign("asg-tikito", "grp-a-tikito", "role-a-tikito-editor")
            .Engine()
            .GetEffectivePermissions(Of(Merchant, Tikito));

        Assert.Equal(DecisionReasonCodes.NoScopeRow, Ineffective(summary, TikitoUpdate).Reason);
    }

    [Fact]
    public void A_row_naming_a_brand_that_no_longer_exists_is_no_scope_row_not_unavailable()
    {
        var summary = OneBrand().RemoveBrand(Brand1).Engine().GetEffectivePermissions(Of(Merchant, Tikito));

        Assert.Equal(DecisionReasonCodes.NoScopeRow, Ineffective(summary, TikitoUpdate).Reason);
    }

    [Fact]
    public void A_disabled_brand_on_one_assignment_and_a_live_brand_on_another_carrying_the_same_key_is_effective()
    {
        var engine = Brands()
            .Assign("asg-tikito", "grp-a-tikito", "role-a-tikito-editor", BrandRow(Brand1))
            .Group("grp-a-tikito-2", OrgA, Tikito, Merchant)
            .Assign("asg-tikito-2", "grp-a-tikito-2", "role-a-tikito-reader", BrandRow(Brand2))
            .DisableBrand(Brand1)
            .Engine();

        var summary = engine.GetEffectivePermissions(Of(Merchant, Tikito));

        // read is carried by both; the live Brand 2 keeps it effective. update is carried by the
        // first only, whose single brand is off.
        Assert.Equal([TikitoRead], summary.EffectivePermissions);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, Ineffective(summary, TikitoUpdate).Reason);
        Assert.True(engine.Brand(Merchant, OrgA, Tikito, TikitoRead, Brand2).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Merchant, OrgA, Tikito, TikitoUpdate, Brand2).Reason);
    }

    // ---- the three answers agree for every brand ------------------------------------------------------

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Effective_means_at_least_one_brand_is_allowed_and_ineffective_means_none_is(bool disableBrand1, bool withdrawBrand2)
    {
        var builder = TwoBrands();
        if (disableBrand1) builder.DisableBrand(Brand1);
        if (withdrawBrand2) builder.BrandInProduct(Brand2, Tikito, active: false);
        var engine = builder.Engine();

        var summary = engine.GetEffectivePermissions(Of(Merchant, Tikito));
        var listing = engine.ResolveScope(Collection(Merchant, Tikito, TikitoUpdate));
        var allowedBrands = new[] { Brand1, Brand2, Brand3 }
            .Where(brand => engine.Brand(Merchant, OrgA, Tikito, TikitoUpdate, brand).Allowed)
            .ToArray();

        Assert.Equal(summary.EffectivePermissions.Contains(TikitoUpdate), allowedBrands.Length > 0);
        Assert.Equal(allowedBrands, listing.Scope!.BrandIds);
    }
}
