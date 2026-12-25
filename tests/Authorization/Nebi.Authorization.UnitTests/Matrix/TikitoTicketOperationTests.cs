using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.UnitTests.Builders;
using Nebi.Authorization.UnitTests.Engine;
using AmEntities = Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.Authorization.UnitTests.Matrix;

/// <summary>
/// The four Tikito ticket keys that had no dedicated scenarios: <c>tikito.ticket.create</c>,
/// <c>tikito.ticket.delete</c>, <c>tikito.ticket.assign</c> and <c>tikito.ticket.close</c>. All four
/// are Brand-scoped in the catalogue; the target is the brand the ticket belongs to (or would be
/// created under). Whether a ticket may actually be created, deleted, re-assigned or closed in its
/// current state is Tikito's workflow, not decided here.
/// </summary>
/// <remarks>
/// Controlled data: org-a with Brand 1–4 (Brand 4 is not given to Tikito), org-b with Brand 5;
/// one operator who is a member of both organizations; one role per key, so every grant is
/// explicit. Nothing depends on the development seed except the last test.
/// </remarks>
public class TikitoTicketOperationTests
{
    private const string OrgA = "org-a";
    private const string OrgB = "org-b";
    private const string Tikito = "tikito";
    private const string Hr = "hr";
    private const string Operator = "operator";
    private const string List = "tikito.ticket.list";
    private const string Read = "tikito.ticket.read";
    private const string Create = "tikito.ticket.create";
    private const string Update = "tikito.ticket.update";
    private const string Delete = "tikito.ticket.delete";
    private const string Assign = "tikito.ticket.assign";
    private const string Close = "tikito.ticket.close";
    private const string Brand1 = "brand-1";
    private const string Brand2 = "brand-2";
    private const string Brand3 = "brand-3";
    private const string Brand4 = "brand-4";
    private const string Brand5 = "brand-5";

    private static AccessConfigurationBuilder Data() => new AccessConfigurationBuilder()
        .Organization(OrgA).Organization(OrgB)
        .User(Operator).Member(Operator, OrgA).Member(Operator, OrgB)
        .Product(Tikito, mode: AmEntities.AuthorizationMode.ScopedRbac).Enable(OrgA, Tikito).Enable(OrgB, Tikito)
        .Product(Hr, mode: AmEntities.AuthorizationMode.ScopedRbac).Enable(OrgA, Hr)
        .Permission(List, Tikito, AmEntities.ScopeDimension.Brand)
        .Permission(Read, Tikito, AmEntities.ScopeDimension.Brand)
        .Permission(Create, Tikito, AmEntities.ScopeDimension.Brand)
        .Permission(Update, Tikito, AmEntities.ScopeDimension.Brand)
        .Permission(Delete, Tikito, AmEntities.ScopeDimension.Brand)
        .Permission(Assign, Tikito, AmEntities.ScopeDimension.Brand)
        .Permission(Close, Tikito, AmEntities.ScopeDimension.Brand)
        .Brand(Brand1, OrgA, Tikito, Hr)
        .Brand(Brand2, OrgA, Tikito)
        .Brand(Brand3, OrgA, Tikito)
        .Brand(Brand4, OrgA, Hr)
        .Brand(Brand5, OrgB, Tikito)
        .Role("role-reader", OrgA, Tikito, Read)
        .Role("role-creator", OrgA, Tikito, Create)
        .Role("role-updater", OrgA, Tikito, Update)
        .Role("role-deleter", OrgA, Tikito, Delete)
        .Role("role-assigner", OrgA, Tikito, Assign)
        .Role("role-closer", OrgA, Tikito, Close)
        .Role("role-b-closer", OrgB, Tikito, Close)
        .Group("grp-1", OrgA, Tikito, Operator)
        .Group("grp-2", OrgA, Tikito, Operator)
        .Group("grp-3", OrgA, Tikito, Operator)
        .Group("grp-b", OrgB, Tikito, Operator);

    private static (ScopeKind, string?) Row(string brand) => (ScopeKind.Brand, brand);
    private static readonly (ScopeKind, string?) AllBrands = (ScopeKind.AllBrandsOfOrganization, null);

    private static AuthorizationDecisionResult On(IAuthorizationDecisionService engine, string key, string brand, string organizationId = OrgA)
        => engine.Brand(Operator, organizationId, Tikito, key, brand);

    private static ScopeResolutionResult Listing(IAuthorizationDecisionService engine, string key, string organizationId = OrgA)
        => engine.ResolveScope(new ScopeResolutionInput { UserId = Operator, OrganizationId = organizationId, ProductId = Tikito, PermissionKey = key });

    // ---- create ---------------------------------------------------------------------------------

    [Fact]
    public void Create_with_a_Brand_1_reach_creates_under_Brand_1_only()
    {
        var engine = Data().Assign("asg", "grp-1", "role-creator", Row(Brand1)).Engine();
        Assert.True(On(engine, Create, Brand1).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, On(engine, Create, Brand2).Reason);
        Assert.Equal([Brand1], Listing(engine, Create).Scope!.BrandIds);
    }

    [Fact]
    public void Create_with_several_brands_creates_under_each_and_not_the_rest()
    {
        var engine = Data().Assign("asg", "grp-1", "role-creator", Row(Brand1), Row(Brand2)).Engine();
        Assert.True(On(engine, Create, Brand1).Allowed);
        Assert.True(On(engine, Create, Brand2).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, On(engine, Create, Brand3).Reason);
    }

    [Theory]
    [InlineData(null, DecisionReasonCodes.TargetMissing)]
    [InlineData("brand-nowhere", DecisionReasonCodes.TargetMissing)]
    [InlineData(Brand5, DecisionReasonCodes.TargetOutsideScope)]
    [InlineData(Brand4, DecisionReasonCodes.TargetUnavailable)]
    public void Create_refuses_a_missing_unknown_foreign_or_never_given_brand(string? brand, string reason)
    {
        var engine = Data().Assign("asg", "grp-1", "role-creator", AllBrands).Engine();
        var result = brand is null ? engine.Decide(Operator, OrgA, Tikito, Create) : On(engine, Create, brand);
        Assert.Equal(reason, result.Reason);
    }

    [Fact]
    public void Create_under_a_disabled_brand_or_a_brand_switched_off_for_Tikito_only_is_unavailable()
    {
        var disabled = Data().Assign("asg", "grp-1", "role-creator", Row(Brand1)).DisableBrand(Brand1).Engine();
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, On(disabled, Create, Brand1).Reason);

        var withdrawn = Data().Assign("asg", "grp-1", "role-creator", Row(Brand1)).BrandInProduct(Brand1, Tikito, active: false).Engine();
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, On(withdrawn, Create, Brand1).Reason);
        // The same brand stays available in HR.
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, On(withdrawn, Create, Brand1).Reason);
    }

    [Fact]
    public void A_brand_added_later_is_not_in_reach_of_an_explicit_row_and_is_in_reach_of_the_wildcard()
    {
        var explicitRow = Data().Assign("asg", "grp-1", "role-creator", Row(Brand1)).Brand("brand-6", OrgA, Tikito).Engine();
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, On(explicitRow, Create, "brand-6").Reason);

        var wildcard = Data().Assign("asg", "grp-1", "role-creator", AllBrands).Brand("brand-6", OrgA, Tikito).Engine();
        Assert.True(On(wildcard, Create, "brand-6").Allowed);
        Assert.Equal([Brand1, Brand2, Brand3, "brand-6"], Listing(wildcard, Create).Scope!.BrandIds);
    }

    [Fact]
    public void Create_is_revoked_with_the_scope_the_permission_the_assignment_the_membership_and_the_product()
    {
        var baseline = Data().Assign("asg", "grp-1", "role-creator", Row(Brand1));
        Assert.True(On(baseline.Engine(), Create, Brand1).Allowed);

        Assert.Equal(DecisionReasonCodes.NoScopeRow, On(Data().Assign("asg", "grp-1", "role-creator", Row(Brand1)).RemoveScopes("asg").Engine(), Create, Brand1).Reason);
        Assert.Equal(DecisionReasonCodes.NoGrant, On(Data().Assign("asg", "grp-1", "role-creator", Row(Brand1)).RemoveRolePermission("role-creator", Create).Engine(), Create, Brand1).Reason);
        Assert.Equal(DecisionReasonCodes.NoGrant, On(Data().Assign("asg", "grp-1", "role-creator", Row(Brand1)).RemoveAssignment("asg").Engine(), Create, Brand1).Reason);
        Assert.Equal(DecisionReasonCodes.OrganizationNotAMember, On(Data().Assign("asg", "grp-1", "role-creator", Row(Brand1)).SetMembership(Operator, OrgA, active: false).Engine(), Create, Brand1).Reason);
        Assert.Equal(DecisionReasonCodes.ProductNotEnabledForOrganization, On(Data().Assign("asg", "grp-1", "role-creator", Row(Brand1)).SetEnablement(OrgA, Tikito, active: false).Engine(), Create, Brand1).Reason);
    }

    [Fact]
    public void Create_through_two_independent_assignments_is_the_union_and_each_is_named_where_it_reaches()
    {
        var engine = Data()
            .Assign("asg-1", "grp-1", "role-creator", Row(Brand1))
            .Assign("asg-2", "grp-2", "role-creator", Row(Brand2))
            .Engine();

        Assert.Equal(["asg-1"], On(engine, Create, Brand1).Via);
        Assert.Equal(["asg-2"], On(engine, Create, Brand2).Via);
        Assert.Equal(["asg-1", "asg-2"], Listing(engine, Create).Via);
        Assert.Equal([Brand1, Brand2], Listing(engine, Create).Scope!.BrandIds);
    }

    // ---- delete ---------------------------------------------------------------------------------

    [Fact]
    public void Delete_inside_the_assigned_brand_is_allowed_and_outside_is_not()
    {
        var engine = Data().Assign("asg", "grp-1", "role-deleter", Row(Brand2)).Engine();
        Assert.True(On(engine, Delete, Brand2).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, On(engine, Delete, Brand1).Reason);
    }

    [Fact]
    public void Read_or_update_without_delete_never_deletes()
    {
        var engine = Data()
            .Assign("asg-read", "grp-1", "role-reader", AllBrands)
            .Assign("asg-update", "grp-2", "role-updater", AllBrands)
            .Engine();

        Assert.True(On(engine, Read, Brand1).Allowed);
        Assert.True(On(engine, Update, Brand1).Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, On(engine, Delete, Brand1).Reason);
    }

    [Fact]
    public void Critical_case_read_over_Brand_1_and_delete_over_Brand_2_on_two_assignments()
    {
        var engine = Data()
            .Assign("asg-a", "grp-1", "role-reader", Row(Brand1))
            .Assign("asg-b", "grp-2", "role-deleter", Row(Brand2))
            .Engine();

        Assert.True(On(engine, Read, Brand1).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, On(engine, Read, Brand2).Reason);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, On(engine, Delete, Brand1).Reason);
        Assert.True(On(engine, Delete, Brand2).Allowed);
        Assert.Equal(["asg-a"], On(engine, Read, Brand2).Via);
        Assert.Equal(["asg-b"], On(engine, Delete, Brand1).Via);
    }

    [Fact]
    public void Delete_revoked_dynamically_then_one_assignment_left_then_the_last_removed()
    {
        var builder = Data()
            .Assign("asg-1", "grp-1", "role-deleter", Row(Brand1))
            .Assign("asg-2", "grp-2", "role-deleter", Row(Brand1), Row(Brand2));
        Assert.Equal(["asg-1", "asg-2"], On(builder.Engine(), Delete, Brand1).Via);

        builder.RemoveAssignment("asg-1");
        Assert.Equal(["asg-2"], On(builder.Engine(), Delete, Brand1).Via);
        Assert.True(On(builder.Engine(), Delete, Brand2).Allowed);

        builder.RemoveAssignment("asg-2");
        Assert.Equal(DecisionReasonCodes.NoGrant, On(builder.Engine(), Delete, Brand1).Reason);
    }

    [Fact]
    public void Delete_over_a_disabled_foreign_or_other_product_brand_and_under_the_wildcard()
    {
        var engine = Data().Assign("asg", "grp-1", "role-deleter", AllBrands).DisableBrand(Brand3).Engine();
        Assert.True(On(engine, Delete, Brand1).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, On(engine, Delete, Brand3).Reason);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, On(engine, Delete, Brand4).Reason);   // HR only
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, On(engine, Delete, Brand5).Reason);  // org-b
        Assert.Equal([Brand1, Brand2], Listing(engine, Delete).Scope!.BrandIds);
    }

    // ---- assign ---------------------------------------------------------------------------------

    [Fact]
    public void Assign_is_decided_against_the_tickets_brand()
    {
        var engine = Data().Assign("asg", "grp-1", "role-assigner", Row(Brand1), Row(Brand3)).Engine();
        Assert.True(On(engine, Assign, Brand1).Allowed);
        Assert.True(On(engine, Assign, Brand3).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, On(engine, Assign, Brand2).Reason);
        Assert.Equal(DecisionReasonCodes.TargetMissing, engine.Decide(Operator, OrgA, Tikito, Assign).Reason);
        // The wrong target type is not the target the key needs.
        Assert.Equal(DecisionReasonCodes.TargetMissing, engine.Decide(Operator, OrgA, Tikito, Assign, "Person", Brand1).Reason);
    }

    [Fact]
    public void Assign_without_an_assignment_and_under_closed_gates()
    {
        Assert.Equal(DecisionReasonCodes.NoGrant, On(Data().Engine(), Assign, Brand1).Reason);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, On(Data().Assign("asg", "grp-1", "role-assigner", Row(Brand1)).DisableBrand(Brand1).Engine(), Assign, Brand1).Reason);
        Assert.Equal(DecisionReasonCodes.ProductNotEnabledForOrganization, On(Data().Assign("asg", "grp-1", "role-assigner", Row(Brand1)).SetEnablement(OrgA, Tikito, active: false).Engine(), Assign, Brand1).Reason);
        Assert.Equal(DecisionReasonCodes.UserDisabled, On(Data().Assign("asg", "grp-1", "role-assigner", Row(Brand1)).SetUserStatus(Operator, active: false).Engine(), Assign, Brand1).Reason);
        Assert.Equal(DecisionReasonCodes.OrganizationNotAMember, On(Data().Assign("asg", "grp-1", "role-assigner", Row(Brand1)).SetMembership(Operator, OrgA, active: false).Engine(), Assign, Brand1).Reason);
    }

    [Fact]
    public void Assign_inherited_through_several_groups_and_revoked_per_assignment_or_scope()
    {
        var builder = Data()
            .Assign("asg-1", "grp-1", "role-assigner", Row(Brand1))
            .Assign("asg-2", "grp-2", "role-assigner", Row(Brand1))
            .Assign("asg-3", "grp-3", "role-assigner", Row(Brand2));
        Assert.Equal(["asg-1", "asg-2"], On(builder.Engine(), Assign, Brand1).Via);

        builder.RemoveAssignment("asg-1");
        Assert.Equal(["asg-2"], On(builder.Engine(), Assign, Brand1).Via);

        builder.RemoveScopes("asg-2");
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, On(builder.Engine(), Assign, Brand1).Reason); // asg-3 still has a row (Brand 2)
        Assert.True(On(builder.Engine(), Assign, Brand2).Allowed);
    }

    [Fact]
    public void Assign_keeps_the_same_assignment_invariant_and_the_organization_boundary()
    {
        var engine = Data()
            .Assign("asg-assign", "grp-1", "role-assigner", Row(Brand1))
            .Assign("asg-read", "grp-2", "role-reader", Row(Brand2))
            .Assign("asg-b", "grp-b", "role-b-closer", Row(Brand5))
            .Engine();

        // The read assignment's Brand 2 does not serve the assign key.
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, On(engine, Assign, Brand2).Reason);
        Assert.Equal(["asg-assign"], On(engine, Assign, Brand2).Via);
        // Organization isolation: org-b's reach is not an org-a reach and vice versa.
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, On(engine, Assign, Brand5).Reason);
        Assert.Equal(DecisionReasonCodes.NoGrant, On(engine, Assign, Brand5, OrgB).Reason);
        Assert.True(On(engine, Close, Brand5, OrgB).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, On(engine, Close, Brand1, OrgB).Reason);
    }

    // ---- close ----------------------------------------------------------------------------------

    [Fact]
    public void Close_inside_and_outside_the_brand_scope()
    {
        var engine = Data().Assign("asg", "grp-1", "role-closer", Row(Brand2)).Engine();
        Assert.True(On(engine, Close, Brand2).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, On(engine, Close, Brand1).Reason);
    }

    [Theory]
    [InlineData("role-reader")]
    [InlineData("role-creator")]
    [InlineData("role-updater")]
    public void A_role_without_close_cannot_close_however_wide_its_reach(string role)
    {
        var engine = Data().Assign("asg", "grp-1", role, AllBrands).Engine();
        Assert.Equal(DecisionReasonCodes.NoGrant, On(engine, Close, Brand1).Reason);
    }

    [Fact]
    public void Close_through_a_custom_role_several_roles_and_several_assignments()
    {
        var engine = Data()
            .Role("role-supervisor", OrgA, Tikito, Read, Update, Close)
            .Assign("asg-closer", "grp-1", "role-closer", Row(Brand1))
            .Assign("asg-supervisor", "grp-2", "role-supervisor", Row(Brand2))
            .Assign("asg-wide", "grp-3", "role-closer", AllBrands)
            .Engine();

        Assert.Equal(["asg-closer", "asg-wide"], On(engine, Close, Brand1).Via);
        Assert.Equal(["asg-supervisor", "asg-wide"], On(engine, Close, Brand2).Via);
        Assert.Equal(["asg-wide"], On(engine, Close, Brand3).Via);
        Assert.Equal(DecisionReasonCodes.NoGrant, On(engine, Delete, Brand1).Reason);
    }

    [Fact]
    public void Close_follows_brand_activation_changes_and_the_wildcard()
    {
        var builder = Data().Assign("asg", "grp-1", "role-closer", AllBrands);
        Assert.Equal([Brand1, Brand2, Brand3], Listing(builder.Engine(), Close).Scope!.BrandIds);

        builder.DisableBrand(Brand2);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, On(builder.Engine(), Close, Brand2).Reason);
        Assert.Equal([Brand1, Brand3], Listing(builder.Engine(), Close).Scope!.BrandIds);

        builder.EnableBrand(Brand2).BrandInProduct(Brand4, Tikito);
        Assert.Equal([Brand1, Brand2, Brand3, Brand4], Listing(builder.Engine(), Close).Scope!.BrandIds);
        Assert.True(On(builder.Engine(), Close, Brand4).Allowed);
    }

    [Fact]
    public void Close_is_revoked_with_the_permission_and_with_the_group_membership()
    {
        Assert.Equal(DecisionReasonCodes.NoGrant, On(Data().Assign("asg", "grp-1", "role-closer", Row(Brand1)).RemoveRolePermission("role-closer", Close).Engine(), Close, Brand1).Reason);
        Assert.Equal(DecisionReasonCodes.NoGrant, On(Data().Assign("asg", "grp-1", "role-closer", Row(Brand1)).RemoveGroupMember("grp-1", Operator).Engine(), Close, Brand1).Reason);
    }

    // ---- the shipped seed ------------------------------------------------------------------------

    [Fact]
    public void The_shipped_seed_decides_the_four_keys_as_the_default_roles_say()
    {
        var engine = TestEngine.Create();

        // Giorgi: Tikito Operator (list, read, create, update, assign) over brand-a-1.
        Assert.True(engine.Brand("user-giorgi", "org-a", "tikito", Create, "brand-a-1").Allowed);
        Assert.True(engine.Brand("user-giorgi", "org-a", "tikito", Assign, "brand-a-1").Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, engine.Brand("user-giorgi", "org-a", "tikito", Close, "brand-a-1").Reason);
        Assert.Equal(DecisionReasonCodes.NoGrant, engine.Brand("user-giorgi", "org-a", "tikito", Delete, "brand-a-1").Reason);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Brand("user-giorgi", "org-a", "tikito", Create, "brand-a-2").Reason);
        // Mariam: Tikito Manager (… close, no delete) over all brands of org-b.
        Assert.True(engine.Brand("user-mariam", "org-b", "tikito", Close, "brand-b-1").Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, engine.Brand("user-mariam", "org-b", "tikito", Delete, "brand-b-1").Reason);
        // Nino: Viewer — none of the four.
        foreach (var key in new[] { Create, Delete, Assign, Close })
        {
            Assert.Equal(DecisionReasonCodes.NoGrant, engine.Brand("user-nino", "org-a", "tikito", key, "brand-a-1").Reason);
        }
    }
}
