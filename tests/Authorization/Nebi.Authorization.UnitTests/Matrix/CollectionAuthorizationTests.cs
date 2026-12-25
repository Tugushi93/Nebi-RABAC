using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.UnitTests.Builders;
using static Nebi.Authorization.UnitTests.Builders.Scenarios;

namespace Nebi.Authorization.UnitTests.Matrix;

/// <summary>
/// Collection permissions: a user receives collection resources only inside their permitted scope.
/// </summary>
/// <remarks>
/// <para>
/// <c>hr.employee.list</c> is a Person-dimension permission and <c>tikito.ticket.list</c> a
/// Brand-dimension one, exactly like the per-record keys of their product. What differs is the
/// question a product asks: a record goes to <c>decide</c> with its target, a collection goes to
/// <c>resolve-scope</c>, which answers with the reach the listing must filter by.
/// </para>
/// <para>
/// List and read are independent keys. Holding one never grants the other, and the reach of one
/// assignment never serves a key it does not carry. A listing permission with no reach is
/// refused, never widened to the organization.
/// </para>
/// </remarks>
public class CollectionAuthorizationTests
{
    private static ScopeResolutionResult List(IAuthorizationDecisionService engine, string userId, string key = EmployeeList, string organizationId = OrgA)
        => engine.ResolveScope(new ScopeResolutionInput { UserId = userId, OrganizationId = organizationId, ProductId = Hr, PermissionKey = key });

    [Fact]
    public void A_listing_is_restricted_to_the_reach_of_the_assignment_that_carries_it()
    {
        // The Finance manager lists Finance: the reach, and nothing else.
        var engine = HrScenario().Assign("asg", "grp-a-managers", "role-a-manager", GroupRow(DgFinance)).Engine();

        var result = List(engine, Manager);

        Assert.True(result.Allowed);
        Assert.Equal(ResolvedScopeKinds.Restricted, result.Scope!.Kind);
        Assert.Equal("Person", result.Scope.Dimension);
        Assert.Equal([DgFinance], result.Scope.DirectoryGroupIds);
        Assert.Empty(result.Scope.PersonIds);
        Assert.False(result.Scope.EveryoneInOrganization);
        Assert.Equal(["asg"], result.Via);
    }

    [Fact]
    public void Two_managers_of_two_units_list_their_own_unit_only()
    {
        var engine = HrScenario()
            .Group("grp-a-engineering", OrgA, Hr, Self)
            .Assign("asg-finance", "grp-a-managers", "role-a-manager", GroupRow(DgFinance))
            .Assign("asg-engineering", "grp-a-engineering", "role-a-manager", GroupRow(DgEngineering))
            .Engine();

        Assert.Equal([DgFinance], List(engine, Manager).Scope!.DirectoryGroupIds);
        Assert.Equal([DgEngineering], List(engine, Self).Scope!.DirectoryGroupIds);
    }

    [Fact]
    public void A_listing_permission_with_no_reach_is_refused_not_widened()
    {
        // The permission is held; no reach is configured. The only safe listing is none, and that
        // is a denial with the reason the decision uses, never an unrestricted scope.
        var engine = HrScenario().Assign("asg", "grp-a-managers", "role-a-manager").Engine();

        var result = List(engine, Manager);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, result.Reason);
        Assert.Null(result.Scope);
        Assert.Equal(["asg"], result.Via);
    }

    [Fact]
    public void Everyone_in_the_organization_is_never_implied_and_must_be_configured()
    {
        var withoutRow = HrScenario().Assign("asg", "grp-a-managers", "role-a-manager", GroupRow(DgFinance)).Engine();
        Assert.False(List(withoutRow, Manager).Scope!.EveryoneInOrganization);
        Assert.Equal(ResolvedScopeKinds.Restricted, List(withoutRow, Manager).Scope!.Kind);

        var withRow = HrScenario().Assign("asg", "grp-a-managers", "role-a-manager", Everyone).Engine();
        var result = List(withRow, Manager);
        Assert.Equal(ResolvedScopeKinds.Unrestricted, result.Scope!.Kind);
        Assert.True(result.Scope.EveryoneInOrganization);
    }

    [Fact]
    public void A_collection_key_decided_over_one_record_follows_the_same_reach()
    {
        // The collection key can also be asked per record, and the answer agrees with the listing.
        var engine = HrScenario().Assign("asg", "grp-a-managers", "role-a-manager", GroupRow(DgFinance)).Engine();

        Assert.True(engine.Person(Manager, OrgA, Hr, EmployeeList, Finance1).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Manager, OrgA, Hr, EmployeeList, Eng1).Reason);
        // Asked without a target, a scoped key is a missing target, never a bulk allow.
        Assert.Equal(DecisionReasonCodes.TargetMissing, engine.Decide(Manager, OrgA, Hr, EmployeeList).Reason);
    }

    [Fact]
    public void List_and_read_are_independent_and_neither_grants_the_other()
    {
        var listOnly = HrScenario().Role("role-a-lister", OrgA, Hr, EmployeeList).Assign("asg-list", "grp-a-managers", "role-a-lister", GroupRow(DgFinance)).Engine();
        Assert.True(List(listOnly, Manager).Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, listOnly.Person(Manager, OrgA, Hr, EmployeeRead, Finance1).Reason);
        Assert.Equal(DecisionReasonCodes.NoGrant, List(listOnly, Manager, EmployeeRead).Reason);

        var readOnly = HrScenario().Assign("asg-read", "grp-a-managers", "role-a-reader", GroupRow(DgFinance)).Engine();
        Assert.True(readOnly.Person(Manager, OrgA, Hr, EmployeeRead, Finance1).Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, List(readOnly, Manager).Reason);
    }

    [Fact]
    public void The_reach_of_a_read_assignment_does_not_serve_a_list_carried_elsewhere()
    {
        // Same-assignment invariant for collections: list is carried with no reach on one
        // assignment; read reaches Finance on another. The listing stays refused.
        var engine = HrScenario()
            .Group("grp-a-readers", OrgA, Hr, Manager)
            .Role("role-a-lister", OrgA, Hr, EmployeeList)
            .Assign("asg-list", "grp-a-managers", "role-a-lister")
            .Assign("asg-read", "grp-a-readers", "role-a-reader", GroupRow(DgFinance))
            .Engine();

        var result = List(engine, Manager);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, result.Reason);
        Assert.Equal(["asg-list"], result.Via);
    }

    [Fact]
    public void A_listing_is_revoked_with_the_permission_with_the_membership_and_with_the_reach()
    {
        var configured = HrScenario().Assign("asg", "grp-a-managers", "role-a-manager", GroupRow(DgFinance));
        Assert.True(List(configured.Engine(), Manager).Allowed);

        Assert.Equal(DecisionReasonCodes.NoGrant, List(HrScenario().Assign("asg", "grp-a-managers", "role-a-manager", GroupRow(DgFinance)).RemoveRolePermission("role-a-manager", EmployeeList).Engine(), Manager).Reason);
        Assert.Equal(DecisionReasonCodes.NoGrant, List(HrScenario().Assign("asg", "grp-a-managers", "role-a-manager", GroupRow(DgFinance)).RemoveGroupMember("grp-a-managers", Manager).Engine(), Manager).Reason);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, List(HrScenario().Assign("asg", "grp-a-managers", "role-a-manager", GroupRow(DgFinance)).RemoveScopes("asg").Engine(), Manager).Reason);
    }

    [Fact]
    public void A_listing_does_not_cross_the_organization()
    {
        var engine = HrScenario().Assign("asg", "grp-a-managers", "role-a-manager", GroupRow(DgFinance)).Member(Manager, OrgB).Engine();

        Assert.True(List(engine, Manager).Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, List(engine, Manager, EmployeeList, OrgB).Reason);
    }

    [Fact]
    public void An_unscoped_key_of_the_same_role_still_needs_no_reach()
    {
        // The one HR key with no dimension: decided without a target, resolved as Unscoped.
        var engine = HrScenario().Assign("asg", "grp-a-managers", "role-a-manager").Engine();

        Assert.True(engine.Decide(Manager, OrgA, Hr, ProfileRead).Allowed);
        Assert.Equal(ResolvedScopeKinds.Unscoped, List(engine, Manager, ProfileRead).Scope!.Kind);
    }

    // ---- brands -------------------------------------------------------------------------------------------------

    private static ScopeResolutionResult Tickets(IAuthorizationDecisionService engine, string userId = Merchant)
        => engine.ResolveScope(new ScopeResolutionInput { UserId = userId, OrganizationId = OrgA, ProductId = Tikito, PermissionKey = TikitoRead });

    [Fact]
    public void An_operator_with_one_brand_lists_that_brand_only()
    {
        var engine = Brands().Assign("asg-tikito", "grp-a-tikito", "role-a-tikito-reader", BrandRow(Brand1)).Engine();

        var result = Tickets(engine);

        Assert.Equal(ResolvedScopeKinds.Restricted, result.Scope!.Kind);
        Assert.Equal([Brand1], result.Scope.BrandIds);
        Assert.True(engine.Brand(Merchant, OrgA, Tikito, TikitoRead, Brand1).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand(Merchant, OrgA, Tikito, TikitoRead, Brand2).Reason);
    }

    [Fact]
    public void An_operator_with_two_brands_lists_exactly_those_and_a_new_brand_does_not_widen_it()
    {
        var builder = Brands().Assign("asg-tikito", "grp-a-tikito", "role-a-tikito-reader", BrandRow(Brand1), BrandRow(Brand2));

        Assert.Equal([Brand1, Brand2], Tickets(builder.Engine()).Scope!.BrandIds);

        var withBrand4 = builder.Brand("brand-4", OrgA, Tikito).Engine();
        Assert.Equal([Brand1, Brand2], Tickets(withBrand4).Scope!.BrandIds);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, withBrand4.Brand(Merchant, OrgA, Tikito, TikitoRead, "brand-4").Reason);
    }

    [Fact]
    public void Disabled_and_withdrawn_brands_are_excluded_from_the_listing()
    {
        var engine = Brands()
            .Assign("asg-tikito", "grp-a-tikito", "role-a-tikito-reader", BrandRow(Brand1), BrandRow(Brand2), BrandRow(Brand3))
            .DisableBrand(Brand2)
            .BrandInProduct(Brand3, Tikito, active: false)
            .Engine();

        Assert.Equal([Brand1], Tickets(engine).Scope!.BrandIds);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, engine.Brand(Merchant, OrgA, Tikito, TikitoRead, Brand2).Reason);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, engine.Brand(Merchant, OrgA, Tikito, TikitoRead, Brand3).Reason);
    }

    [Fact]
    public void An_explicit_all_brands_row_lists_the_currently_eligible_brands_only()
    {
        var builder = Brands().Assign("asg-all", "grp-a-tikito", "role-a-tikito-reader", AllBrands);

        var all = Tickets(builder.Engine());
        Assert.Equal(ResolvedScopeKinds.Unrestricted, all.Scope!.Kind);
        Assert.True(all.Scope.AllBrandsOfOrganization);
        Assert.Equal([Brand1, Brand2, Brand3], all.Scope.BrandIds);

        var oneOff = Tickets(builder.DisableBrand(Brand1).Engine());
        Assert.Equal([Brand2, Brand3], oneOff.Scope!.BrandIds);

        var later = Tickets(builder.Brand("brand-4", OrgA, Tikito).Engine());
        Assert.Equal([Brand2, Brand3, "brand-4"], later.Scope!.BrandIds);
    }

    [Fact]
    public void An_empty_set_of_eligible_brands_never_means_every_brand()
    {
        // The wildcard is configured, and nothing is eligible: every brand of the organization is
        // off in this product. The reach is reported as Restricted over nothing, so a product
        // that filters by the list shows nothing, and a product that only read the kind cannot
        // mistake it for "no filter".
        var engine = Brands()
            .Assign("asg-all", "grp-a-tikito", "role-a-tikito-reader", AllBrands)
            .BrandInProduct(Brand1, Tikito, active: false)
            .BrandInProduct(Brand2, Tikito, active: false)
            .BrandInProduct(Brand3, Tikito, active: false)
            .Engine();

        var result = Tickets(engine);

        Assert.True(result.Allowed);
        Assert.Equal(ResolvedScopeKinds.Restricted, result.Scope!.Kind);
        Assert.True(result.Scope.AllBrandsOfOrganization);
        Assert.Empty(result.Scope.BrandIds);

        foreach (var brand in new[] { Brand1, Brand2, Brand3 })
        {
            Assert.Equal(DecisionReasonCodes.TargetUnavailable, engine.Brand(Merchant, OrgA, Tikito, TikitoRead, brand).Reason);
        }
    }

    [Fact]
    public void Every_brand_a_listing_names_is_allowed_per_target_and_every_other_is_not()
    {
        var engine = Brands()
            .Assign("asg-tikito", "grp-a-tikito", "role-a-tikito-reader", BrandRow(Brand1), BrandRow(Brand3))
            .Brand("brand-4", OrgA, Tikito)
            .DisableBrand(Brand3)
            .Engine();

        var listed = Tickets(engine).Scope!.BrandIds;

        foreach (var brand in new[] { Brand1, Brand2, Brand3, "brand-4", BrandB1 })
        {
            Assert.Equal(listed.Contains(brand), engine.Brand(Merchant, OrgA, Tikito, TikitoRead, brand).Allowed);
        }
    }
}
