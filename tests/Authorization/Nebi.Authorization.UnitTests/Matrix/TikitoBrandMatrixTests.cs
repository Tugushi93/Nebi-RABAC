using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.UnitTests.Builders;
using Nebi.Authorization.UnitTests.Engine;
using AmEntities = Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.Authorization.UnitTests.Matrix;

/// <summary>
/// The Tikito brand cases of requirement 11, over the brand layout the requirement names:
/// Brands 1 to 4 belong to Organization A, Brands 5 and 6 to Organization B.
/// </summary>
/// <remarks>
/// <para>
/// One operator is a member of both organizations. Every case is asked three ways — the
/// per-brand decision, the collection resolution a listing filters by, and the administrative
/// summary — because a product reads all three and they must never disagree.
/// </para>
/// <para>
/// HR holds a Brand key of its own over the same brands. It appears here only to show that a
/// Tikito reach is a Tikito reach: the same brand in HR is decided by HR's own assignment.
/// </para>
/// </remarks>
public class TikitoBrandMatrixTests
{
    private const string OrgA = "org-a";
    private const string OrgB = "org-b";
    private const string Operator = "operator";
    private const string Tikito = "tikito";
    private const string Hr = "hr";
    private const string List = "tikito.ticket.list";
    private const string Read = "tikito.ticket.read";
    private const string Update = "tikito.ticket.update";
    private const string Report = "tikito.report.read";
    private const string HrBrandReport = "hr.brand-report.read";
    private const string Brand1 = "brand-1";
    private const string Brand2 = "brand-2";
    private const string Brand3 = "brand-3";
    private const string Brand4 = "brand-4";
    private const string Brand5 = "brand-5";
    private const string Brand6 = "brand-6";
    private const string Assignment = "asg-a-operator";

    private static readonly string[] OrgABrands = [Brand1, Brand2, Brand3, Brand4];
    private static readonly string[] OrgBBrands = [Brand5, Brand6];

    /// <summary>Both organizations subscribe to Tikito and HR; the operator holds nothing yet.</summary>
    private static AccessConfigurationBuilder Layout() => new AccessConfigurationBuilder()
        .Organization(OrgA).Organization(OrgB)
        .User(Operator).Member(Operator, OrgA).Member(Operator, OrgB)
        .Product(Tikito, mode: AmEntities.AuthorizationMode.ScopedRbac).Enable(OrgA, Tikito).Enable(OrgB, Tikito)
        .Product(Hr, mode: AmEntities.AuthorizationMode.ScopedRbac).Enable(OrgA, Hr).Enable(OrgB, Hr)
        .Permission(List, Tikito, AmEntities.ScopeDimension.Brand)
        .Permission(Read, Tikito, AmEntities.ScopeDimension.Brand)
        .Permission(Update, Tikito, AmEntities.ScopeDimension.Brand)
        .Permission(Report, Tikito)
        .Permission(HrBrandReport, Hr, AmEntities.ScopeDimension.Brand)
        .Brand(Brand1, OrgA, Tikito, Hr)
        .Brand(Brand2, OrgA, Tikito, Hr)
        .Brand(Brand3, OrgA, Tikito, Hr)
        .Brand(Brand4, OrgA, Tikito, Hr)
        .Brand(Brand5, OrgB, Tikito, Hr)
        .Brand(Brand6, OrgB, Tikito, Hr)
        .Role("role-a-operator", OrgA, Tikito, List, Read, Update, Report)
        .Role("role-a-lister", OrgA, Tikito, List)
        .Role("role-a-reader", OrgA, Tikito, Read)
        .Role("role-a-hr-brand", OrgA, Hr, HrBrandReport)
        .Role("role-b-operator", OrgB, Tikito, List, Read, Update)
        .Group("grp-a-operators", OrgA, Tikito, Operator)
        .Group("grp-a-listers", OrgA, Tikito, Operator)
        .Group("grp-a-readers", OrgA, Tikito, Operator)
        .Group("grp-a-hr", OrgA, Hr, Operator)
        .Group("grp-b-operators", OrgB, Tikito, Operator);

    private static AccessConfigurationBuilder OperatorWith(params (ScopeKind Kind, string? Value)[] rows)
        => Layout().Assign(Assignment, "grp-a-operators", "role-a-operator", rows);

    private static (ScopeKind, string?) Row(string brand) => (ScopeKind.Brand, brand);

    private static readonly (ScopeKind, string?) Every = (ScopeKind.AllBrandsOfOrganization, null);

    private static ScopeResolutionResult Listing(IAuthorizationDecisionService engine, string key = List, string organizationId = OrgA)
        => engine.ResolveScope(new ScopeResolutionInput { UserId = Operator, OrganizationId = organizationId, ProductId = Tikito, PermissionKey = key });

    private static EffectivePermissionsResult Summary(IAuthorizationDecisionService engine, string organizationId = OrgA)
        => engine.GetEffectivePermissions(new EffectivePermissionsInput { UserId = Operator, OrganizationId = organizationId, ProductId = Tikito });

    /// <summary>Which of the organization's brands the decision allows for one key.</summary>
    private static string[] AllowedBrands(IAuthorizationDecisionService engine, string key, string organizationId = OrgA)
        => [.. (organizationId == OrgA ? OrgABrands : OrgBBrands).Where(brand => engine.Brand(Operator, organizationId, Tikito, key, brand).Allowed)];

    // ---- one brand, two brands, every brand -------------------------------------------------------------

    [Fact]
    public void An_operator_with_Brand_1_reaches_Brand_1_only()
    {
        var engine = OperatorWith(Row(Brand1)).Engine();

        Assert.Equal([Brand1], AllowedBrands(engine, Update));
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Operator, OrgA, Tikito, Update, Brand2).Reason);
        Assert.Equal([Brand1], Listing(engine).Scope!.BrandIds);
        Assert.Equal(ResolvedScopeKinds.Restricted, Listing(engine).Scope!.Kind);
        Assert.Equal([Report, List, Read, Update], Summary(engine).EffectivePermissions);
    }

    [Fact]
    public void An_operator_with_Brand_1_and_Brand_2_reaches_exactly_those_two()
    {
        var engine = OperatorWith(Row(Brand1), Row(Brand2)).Engine();

        Assert.Equal([Brand1, Brand2], AllowedBrands(engine, Read));
        Assert.Equal([Brand1, Brand2], Listing(engine, Read).Scope!.BrandIds);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Operator, OrgA, Tikito, Read, Brand3).Reason);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Operator, OrgA, Tikito, Read, Brand4).Reason);
    }

    [Fact]
    public void An_operator_with_every_brand_of_the_organization_reaches_Brands_1_to_4_and_nothing_of_organization_B()
    {
        var engine = OperatorWith(Every).Engine();

        Assert.Equal(OrgABrands, AllowedBrands(engine, Update));
        var listing = Listing(engine).Scope!;
        Assert.Equal(ResolvedScopeKinds.Unrestricted, listing.Kind);
        Assert.Equal(OrgABrands, listing.BrandIds);
        Assert.True(listing.AllBrandsOfOrganization);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Operator, OrgA, Tikito, Update, Brand5).Reason);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Operator, OrgA, Tikito, Update, Brand6).Reason);
    }

    [Fact]
    public void Naming_all_four_brands_individually_is_restricted_not_unrestricted_and_does_not_follow_a_fifth()
    {
        var engine = OperatorWith(Row(Brand1), Row(Brand2), Row(Brand3), Row(Brand4)).Engine();

        var listing = Listing(engine).Scope!;
        Assert.Equal(ResolvedScopeKinds.Restricted, listing.Kind);
        Assert.Equal(OrgABrands, listing.BrandIds);
        Assert.False(listing.AllBrandsOfOrganization);

        var later = OperatorWith(Row(Brand1), Row(Brand2), Row(Brand3), Row(Brand4)).Brand("brand-7", OrgA, Tikito).Engine();
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, later.Brand(Operator, OrgA, Tikito, Update, "brand-7").Reason);
        Assert.Equal(OrgABrands, Listing(later).Scope!.BrandIds);
    }

    [Fact]
    public void A_brand_created_later_is_in_reach_of_the_wildcard_and_not_of_an_explicit_row()
    {
        var wildcard = OperatorWith(Every).Brand("brand-7", OrgA, Tikito).Engine();
        Assert.True(wildcard.Brand(Operator, OrgA, Tikito, Read, "brand-7").Allowed);
        Assert.Equal([Brand1, Brand2, Brand3, Brand4, "brand-7"], Listing(wildcard, Read).Scope!.BrandIds);

        var explicitRow = OperatorWith(Row(Brand1)).Brand("brand-7", OrgA, Tikito).Engine();
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, explicitRow.Brand(Operator, OrgA, Tikito, Read, "brand-7").Reason);
        Assert.Equal([Brand1], Listing(explicitRow, Read).Scope!.BrandIds);
    }

    // ---- the other organization ----------------------------------------------------------------------

    [Fact]
    public void Brands_5_and_6_are_not_in_reach_under_organization_A_whatever_the_row_says()
    {
        var engine = OperatorWith(Every).Engine();

        // Asked under org-a: the brand belongs elsewhere, so it is outside the reach.
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Operator, OrgA, Tikito, Read, Brand5).Reason);
        // Asked under org-b, where the operator is a member and holds nothing: no grant at all.
        Assert.Equal(DecisionReasonCodes.NoGrant, engine.Brand(Operator, OrgB, Tikito, Read, Brand5).Reason);
        Assert.Equal(DecisionReasonCodes.NoGrant, Listing(engine, Read, OrgB).Reason);
        Assert.Empty(Summary(engine, OrgB).ConfiguredPermissions);
    }

    [Fact]
    public void A_reach_in_organization_B_over_Brand_5_is_decided_in_B_and_never_in_A()
    {
        var engine = OperatorWith(Row(Brand1))
            .Assign("asg-b-operator", "grp-b-operators", "role-b-operator", Row(Brand5))
            .Engine();

        Assert.Equal([Brand5], AllowedBrands(engine, Update, OrgB));
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Operator, OrgB, Tikito, Update, Brand6).Reason);
        Assert.Equal([Brand5], Listing(engine, Update, OrgB).Scope!.BrandIds);
        // The org-b reach does not leak into org-a, and vice versa.
        Assert.Equal([Brand1], AllowedBrands(engine, Update, OrgA));
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Operator, OrgA, Tikito, Update, Brand5).Reason);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Operator, OrgB, Tikito, Update, Brand1).Reason);
    }

    // ---- disabled, withdrawn, restored ---------------------------------------------------------------

    [Fact]
    public void A_disabled_brand_is_unavailable_under_an_explicit_row_and_under_the_wildcard()
    {
        var explicitRow = OperatorWith(Row(Brand1), Row(Brand2)).DisableBrand(Brand2).Engine();
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, explicitRow.Brand(Operator, OrgA, Tikito, Update, Brand2).Reason);
        Assert.True(explicitRow.Brand(Operator, OrgA, Tikito, Update, Brand1).Allowed);
        Assert.Equal([Brand1], Listing(explicitRow).Scope!.BrandIds);
        Assert.Contains(Update, Summary(explicitRow).EffectivePermissions);

        var wildcard = OperatorWith(Every).DisableBrand(Brand2).Engine();
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, wildcard.Brand(Operator, OrgA, Tikito, Update, Brand2).Reason);
        Assert.Equal([Brand1, Brand3, Brand4], Listing(wildcard).Scope!.BrandIds);
        Assert.Equal(ResolvedScopeKinds.Unrestricted, Listing(wildcard).Scope!.Kind);
    }

    [Fact]
    public void A_brand_withdrawn_from_Tikito_is_unavailable_in_Tikito_and_still_a_reach_in_HR()
    {
        var engine = OperatorWith(Row(Brand1))
            .Assign("asg-a-hr-brand", "grp-a-hr", "role-a-hr-brand", Row(Brand1))
            .BrandInProduct(Brand1, Tikito, active: false)
            .Engine();

        Assert.Equal(DecisionReasonCodes.TargetUnavailable, engine.Brand(Operator, OrgA, Tikito, Update, Brand1).Reason);
        Assert.Empty(Listing(engine).Scope!.BrandIds);
        Assert.DoesNotContain(Update, Summary(engine).EffectivePermissions);
        // HR's own Brand key over the same brand is HR's business, decided by HR's assignment.
        Assert.True(engine.Brand(Operator, OrgA, Hr, HrBrandReport, Brand1).Allowed);
    }

    [Fact]
    public void A_brand_the_product_was_never_given_is_unavailable_not_outside_scope()
    {
        var engine = OperatorWith(Every).Brand("brand-hr-only", OrgA, Hr).Engine();

        Assert.Equal(DecisionReasonCodes.TargetUnavailable, engine.Brand(Operator, OrgA, Tikito, Read, "brand-hr-only").Reason);
        Assert.DoesNotContain("brand-hr-only", Listing(engine, Read).Scope!.BrandIds);
    }

    [Fact]
    public void Re_enabling_a_brand_restores_what_is_still_configured()
    {
        var engine = OperatorWith(Row(Brand1), Row(Brand2)).DisableBrand(Brand2).EnableBrand(Brand2).Engine();

        Assert.Equal([Brand1, Brand2], AllowedBrands(engine, Update));
        Assert.Equal([Brand1, Brand2], Listing(engine).Scope!.BrandIds);
    }

    // ---- no reach, list versus read, the unscoped report --------------------------------------------

    [Fact]
    public void A_held_brand_key_with_no_row_is_no_scope_row_for_every_brand_and_for_the_listing()
    {
        var engine = OperatorWith().Engine();

        foreach (var brand in OrgABrands)
        {
            Assert.Equal(DecisionReasonCodes.NoScopeRow, engine.Brand(Operator, OrgA, Tikito, Read, brand).Reason);
        }

        Assert.Equal(DecisionReasonCodes.NoScopeRow, Listing(engine).Reason);
        Assert.Equal(DecisionReasonCodes.TargetMissing, engine.Decide(Operator, OrgA, Tikito, List).Reason);
        Assert.Equal([Report], Summary(engine).EffectivePermissions);
    }

    [Fact]
    public void List_and_read_are_independent_keys_and_a_reach_serves_only_the_keys_its_assignment_carries()
    {
        var engine = Layout()
            .Assign("asg-a-lister", "grp-a-listers", "role-a-lister", Row(Brand1))
            .Assign("asg-a-reader", "grp-a-readers", "role-a-reader", Row(Brand2))
            .Engine();

        Assert.Equal([Brand1], Listing(engine, List).Scope!.BrandIds);
        Assert.Equal([Brand2], Listing(engine, Read).Scope!.BrandIds);
        Assert.True(engine.Brand(Operator, OrgA, Tikito, Read, Brand2).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Operator, OrgA, Tikito, Read, Brand1).Reason);
        Assert.Equal(DecisionReasonCodes.NoGrant, engine.Brand(Operator, OrgA, Tikito, Update, Brand1).Reason);
        Assert.Equal(DecisionReasonCodes.NoGrant, Listing(engine, Update).Reason);
    }

    [Fact]
    public void The_report_needs_no_brand_and_the_brand_keys_do_not_follow_it()
    {
        var engine = OperatorWith().Engine();

        Assert.True(engine.Decide(Operator, OrgA, Tikito, Report).Allowed);
        Assert.Equal(ResolvedScopeKinds.Unscoped, Listing(engine, Report).Scope!.Kind);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, engine.Brand(Operator, OrgA, Tikito, Read, Brand1).Reason);
    }

    // ---- the collection never exceeds the assignment, in any order ----------------------------------

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    public void Every_brand_the_listing_names_is_allowed_and_every_other_is_not_whatever_the_table_order(int seed)
    {
        var builder = OperatorWith(Row(Brand1), Row(Brand3))
            .Group("grp-a-second", OrgA, Tikito, Operator)
            .Assign("asg-a-second", "grp-a-second", "role-a-reader", Row(Brand4))
            .DisableBrand(Brand3);
        var engine = TestEngine.Create(builder.BuildShuffled(seed));

        foreach (var key in new[] { List, Read, Update })
        {
            var listed = Listing(engine, key).Scope!.BrandIds;
            Assert.Equal(AllowedBrands(engine, key), listed);
        }

        Assert.Equal([Brand1], Listing(engine, Update).Scope!.BrandIds);
        Assert.Equal([Brand1, Brand4], Listing(engine, Read).Scope!.BrandIds);
        Assert.Equal(["asg-a-operator", "asg-a-second"], Listing(engine, Read).Via);
    }
}
