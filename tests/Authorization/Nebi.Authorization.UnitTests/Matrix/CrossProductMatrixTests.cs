using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.UnitTests.Builders;
using AmEntities = Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.Authorization.UnitTests.Matrix;

/// <summary>
/// One user holding something in all four products at once (requirement 14): HR Manager over
/// Finance, Tikito Operator over Brands 1 and 2, Chat message sender, CRM read-only.
/// </summary>
/// <remarks>
/// <para>
/// Each mutation is applied on top of the previous one, and after every mutation all four
/// products are re-verified: the decision, the collection resolution and the administrative
/// summary. A change in one product must move exactly that product, and a change above the
/// products (the membership) must move all four together.
/// </para>
/// </remarks>
public class CrossProductMatrixTests
{
    private const string OrgA = "org-a";
    private const string User = "multi";
    private const string Hr = "hr";
    private const string Tikito = "tikito";
    private const string Chat = "chat";
    private const string Crm = "crm";
    private const string HrList = "hr.employee.list";
    private const string HrRead = "hr.employee.read";
    private const string HrUpdate = "hr.employee.update";
    private const string TikitoList = "tikito.ticket.list";
    private const string TikitoRead = "tikito.ticket.read";
    private const string TikitoUpdate = "tikito.ticket.update";
    private const string ChatSend = "chat.message.send";
    private const string ChatRead = "chat.message.read";
    private const string CrmRead = "crm.customer.read";
    private const string CrmUpdate = "crm.customer.update";
    private const string Finance1 = "emp-finance-1";
    private const string Finance2 = "emp-finance-2";
    private const string Eng1 = "emp-eng-1";
    private const string DgFinance = "dg-finance";
    private const string Brand1 = "brand-1";
    private const string Brand2 = "brand-2";
    private const string Brand3 = "brand-3";

    private static AccessConfigurationBuilder Persona() => new AccessConfigurationBuilder()
        .Organization(OrgA)
        .User(User).Member(User, OrgA)
        .Product(Hr, mode: AmEntities.AuthorizationMode.ScopedRbac).Enable(OrgA, Hr)
        .Product(Tikito, mode: AmEntities.AuthorizationMode.ScopedRbac).Enable(OrgA, Tikito)
        .Product(Chat).Enable(OrgA, Chat)
        .Product(Crm).Enable(OrgA, Crm)
        .Permission(HrList, Hr, AmEntities.ScopeDimension.Person)
        .Permission(HrRead, Hr, AmEntities.ScopeDimension.Person)
        .Permission(HrUpdate, Hr, AmEntities.ScopeDimension.Person)
        .Permission(TikitoList, Tikito, AmEntities.ScopeDimension.Brand)
        .Permission(TikitoRead, Tikito, AmEntities.ScopeDimension.Brand)
        .Permission(TikitoUpdate, Tikito, AmEntities.ScopeDimension.Brand)
        .Permission(ChatSend, Chat)
        .Permission(ChatRead, Chat)
        .Permission(CrmRead, Crm)
        .Permission(CrmUpdate, Crm)
        .Department("dept-finance", OrgA).Department("dept-eng", OrgA)
        .Employee(Finance1, OrgA, "dept-finance").Employee(Finance2, OrgA, "dept-finance").Employee(Eng1, OrgA, "dept-eng")
        .DirectoryGroup(DgFinance, OrgA, AmEntities.DirectoryGroupKind.OrganizationalUnit, Finance1, Finance2)
        .Brand(Brand1, OrgA, Tikito).Brand(Brand2, OrgA, Tikito).Brand(Brand3, OrgA, Tikito)
        .Role("role-hr-manager", OrgA, Hr, HrList, HrRead, HrUpdate)
        .Role("role-tikito-operator", OrgA, Tikito, TikitoList, TikitoRead, TikitoUpdate)
        .Role("role-chat-sender", OrgA, Chat, ChatSend)
        .Role("role-crm-reader", OrgA, Crm, CrmRead)
        .Group("grp-hr", OrgA, Hr, User)
        .Group("grp-tikito", OrgA, Tikito, User)
        .Group("grp-chat", OrgA, Chat, User)
        .Group("grp-crm", OrgA, Crm, User)
        .Assign("asg-hr", "grp-hr", "role-hr-manager", (ScopeKind.DirectoryGroup, DgFinance))
        .Assign("asg-tikito", "grp-tikito", "role-tikito-operator", (ScopeKind.Brand, Brand1), (ScopeKind.Brand, Brand2))
        .Assign("asg-chat", "grp-chat", "role-chat-sender")
        .Assign("asg-crm", "grp-crm", "role-crm-reader");

    /// <summary>What every product is expected to answer at one point of the story.</summary>
    private sealed record Expectation(
        string HrFinance1,
        string HrFinance2,
        string HrEng1,
        string HrListReason,
        string[] HrListGroups,
        string TikitoBrand1,
        string TikitoBrand2,
        string TikitoBrand3,
        string[] TikitoListBrands,
        string TikitoListReason,
        string ChatSend,
        string ChatRead,
        string CrmRead,
        string CrmUpdate,
        string[] HrEffective,
        string[] TikitoEffective,
        string[] ChatEffective,
        string[] CrmEffective);

    private static readonly Expectation Baseline = new(
        HrFinance1: DecisionReasonCodes.Allowed, HrFinance2: DecisionReasonCodes.Allowed, HrEng1: DecisionReasonCodes.TargetOutsideScope,
        HrListReason: DecisionReasonCodes.Allowed, HrListGroups: [DgFinance],
        TikitoBrand1: DecisionReasonCodes.Allowed, TikitoBrand2: DecisionReasonCodes.Allowed, TikitoBrand3: DecisionReasonCodes.TargetOutsideScope,
        TikitoListBrands: [Brand1, Brand2], TikitoListReason: DecisionReasonCodes.Allowed,
        ChatSend: DecisionReasonCodes.Allowed, ChatRead: DecisionReasonCodes.NoGrant,
        CrmRead: DecisionReasonCodes.Allowed, CrmUpdate: DecisionReasonCodes.NoGrant,
        HrEffective: [HrList, HrRead, HrUpdate], TikitoEffective: [TikitoList, TikitoRead, TikitoUpdate],
        ChatEffective: [ChatSend], CrmEffective: [CrmRead]);

    private static void VerifyAll(IAuthorizationDecisionService engine, Expectation expected, string step)
    {
        // HR: per person, the listing, the summary.
        Assert.True(expected.HrFinance1 == engine.Person(User, OrgA, Hr, HrUpdate, Finance1).Reason, $"{step}: HR update of Finance 1");
        Assert.True(expected.HrFinance2 == engine.Person(User, OrgA, Hr, HrRead, Finance2).Reason, $"{step}: HR read of Finance 2");
        Assert.True(expected.HrEng1 == engine.Person(User, OrgA, Hr, HrRead, Eng1).Reason, $"{step}: HR read of Engineering 1");
        var hrListing = engine.ResolveScope(Ask(Hr, HrList));
        Assert.True(expected.HrListReason == hrListing.Reason, $"{step}: HR listing reason");
        Assert.Equal(expected.HrListGroups, hrListing.Scope?.DirectoryGroupIds ?? []);
        Assert.Equal(expected.HrEffective, engine.GetEffectivePermissions(Of(Hr)).EffectivePermissions);

        // Tikito: per brand, the listing, the summary.
        Assert.True(expected.TikitoBrand1 == engine.Brand(User, OrgA, Tikito, TikitoUpdate, Brand1).Reason, $"{step}: Tikito Brand 1");
        Assert.True(expected.TikitoBrand2 == engine.Brand(User, OrgA, Tikito, TikitoUpdate, Brand2).Reason, $"{step}: Tikito Brand 2");
        Assert.True(expected.TikitoBrand3 == engine.Brand(User, OrgA, Tikito, TikitoUpdate, Brand3).Reason, $"{step}: Tikito Brand 3");
        var tikitoListing = engine.ResolveScope(Ask(Tikito, TikitoList));
        Assert.True(expected.TikitoListReason == tikitoListing.Reason, $"{step}: Tikito listing reason");
        Assert.Equal(expected.TikitoListBrands, tikitoListing.Scope?.BrandIds ?? []);
        Assert.Equal(expected.TikitoEffective, engine.GetEffectivePermissions(Of(Tikito)).EffectivePermissions);

        // Chat and CRM: held or not, and the summary.
        Assert.True(expected.ChatSend == engine.Decide(User, OrgA, Chat, ChatSend).Reason, $"{step}: Chat send");
        Assert.True(expected.ChatRead == engine.Decide(User, OrgA, Chat, ChatRead).Reason, $"{step}: Chat read");
        Assert.True(expected.CrmRead == engine.Decide(User, OrgA, Crm, CrmRead).Reason, $"{step}: CRM read");
        Assert.True(expected.CrmUpdate == engine.Decide(User, OrgA, Crm, CrmUpdate).Reason, $"{step}: CRM update");
        Assert.Equal(expected.ChatEffective, engine.GetEffectivePermissions(Of(Chat)).EffectivePermissions);
        Assert.Equal(expected.CrmEffective, engine.GetEffectivePermissions(Of(Crm)).EffectivePermissions);

        // The configuration is never deleted by any of the mutations below; only its effect moves.
        Assert.True(engine.GetEffectivePermissions(Of(Hr)).ConfiguredPermissions.Count == 3, $"{step}: HR configuration kept");
        Assert.True(engine.GetEffectivePermissions(Of(Tikito)).ConfiguredPermissions.Count == 3, $"{step}: Tikito configuration kept");
        Assert.True(engine.GetEffectivePermissions(Of(Crm)).ConfiguredPermissions.Count == 1, $"{step}: CRM configuration kept");
    }

    private static ScopeResolutionInput Ask(string product, string key)
        => new() { UserId = User, OrganizationId = OrgA, ProductId = product, PermissionKey = key };

    private static EffectivePermissionsInput Of(string product)
        => new() { UserId = User, OrganizationId = OrgA, ProductId = product };

    [Fact]
    public void The_persona_holds_exactly_what_was_configured_in_each_of_the_four_products()
        => VerifyAll(Persona().Engine(), Baseline, "baseline");

    [Fact]
    public void Six_mutations_in_sequence_each_move_exactly_what_they_touch_and_all_four_products_are_re_verified_every_time()
    {
        var builder = Persona();
        VerifyAll(builder.Engine(), Baseline, "0 baseline");

        // 1. The membership is switched off: every product closes for the same reason, nothing is deleted.
        builder.SetMembership(User, OrgA, active: false);
        var closed = Baseline with
        {
            HrFinance1 = DecisionReasonCodes.OrganizationNotAMember, HrFinance2 = DecisionReasonCodes.OrganizationNotAMember, HrEng1 = DecisionReasonCodes.OrganizationNotAMember,
            HrListReason = DecisionReasonCodes.OrganizationNotAMember, HrListGroups = [],
            TikitoBrand1 = DecisionReasonCodes.OrganizationNotAMember, TikitoBrand2 = DecisionReasonCodes.OrganizationNotAMember, TikitoBrand3 = DecisionReasonCodes.OrganizationNotAMember,
            TikitoListReason = DecisionReasonCodes.OrganizationNotAMember, TikitoListBrands = [],
            ChatSend = DecisionReasonCodes.OrganizationNotAMember, ChatRead = DecisionReasonCodes.OrganizationNotAMember,
            CrmRead = DecisionReasonCodes.OrganizationNotAMember, CrmUpdate = DecisionReasonCodes.OrganizationNotAMember,
            HrEffective = [], TikitoEffective = [], ChatEffective = [], CrmEffective = []
        };
        VerifyAll(builder.Engine(), closed, "1 membership disabled");
        foreach (var product in new[] { Hr, Tikito, Chat, Crm })
        {
            Assert.Equal(DecisionReasonCodes.OrganizationNotAMember, builder.Engine().GetEffectivePermissions(Of(product)).Reason);
        }

        // 2. Switched back on: the baseline, untouched.
        builder.SetMembership(User, OrgA, active: true);
        VerifyAll(builder.Engine(), Baseline, "2 membership reactivated");

        // 3. The HR reach is narrowed from the Finance unit to one named person: HR moves, nothing else.
        builder.RemoveScopes("asg-hr").Scope("asg-hr", ScopeKind.Person, Finance1);
        var narrowed = Baseline with { HrFinance2 = DecisionReasonCodes.TargetOutsideScope, HrListGroups = [] };
        VerifyAll(builder.Engine(), narrowed, "3 HR reach narrowed");
        Assert.Equal([Finance1], builder.Engine().ResolveScope(Ask(Hr, HrList)).Scope!.PersonIds);

        // 4. Brand 1 is disabled by the platform: Tikito loses that brand and keeps Brand 2.
        builder.DisableBrand(Brand1);
        var brandOff = narrowed with { TikitoBrand1 = DecisionReasonCodes.TargetUnavailable, TikitoListBrands = [Brand2] };
        VerifyAll(builder.Engine(), brandOff, "4 brand 1 disabled");

        // 5. The Chat permission is removed from the role: Chat is held no more; the assignment stays.
        builder.RemoveRolePermission("role-chat-sender", ChatSend);
        var chatOff = brandOff with { ChatSend = DecisionReasonCodes.NoGrant, ChatEffective = [] };
        VerifyAll(builder.Engine(), chatOff, "5 chat permission removed");
        Assert.Contains(builder.Engine().GetEffectivePermissions(Of(Chat)).Assignments, assignment => assignment.AssignmentId == "asg-chat");

        // 6. CRM is disabled for the organization: CRM answers with the activation; the rest stands.
        builder.SetEnablement(OrgA, Crm, active: false);
        var crmOff = chatOff with
        {
            CrmRead = DecisionReasonCodes.ProductNotEnabledForOrganization,
            CrmUpdate = DecisionReasonCodes.ProductNotEnabledForOrganization,
            CrmEffective = []
        };
        VerifyAll(builder.Engine(), crmOff, "6 CRM disabled for the organization");
        Assert.Equal(DecisionReasonCodes.ProductNotEnabledForOrganization, builder.Engine().GetEffectivePermissions(Of(Crm)).Reason);

        // Undoing the last three in reverse order returns exactly to the narrowed state of step 3.
        builder.SetEnablement(OrgA, Crm, active: true).RolePermission("role-chat-sender", ChatSend).EnableBrand(Brand1);
        VerifyAll(builder.Engine(), narrowed, "7 steps 4 to 6 undone");
    }

    [Fact]
    public void Removing_the_user_from_one_products_group_revokes_that_product_only()
    {
        var engine = Persona().RemoveGroupMember("grp-tikito", User).Engine();

        var tikitoGone = Baseline with
        {
            TikitoBrand1 = DecisionReasonCodes.NoGrant, TikitoBrand2 = DecisionReasonCodes.NoGrant, TikitoBrand3 = DecisionReasonCodes.NoGrant,
            TikitoListReason = DecisionReasonCodes.NoGrant, TikitoListBrands = [], TikitoEffective = []
        };

        // Everything but the Tikito configuration count holds; Tikito's configuration is gone with the membership.
        Assert.Equal(DecisionReasonCodes.NoGrant, engine.Brand(User, OrgA, Tikito, TikitoUpdate, Brand1).Reason);
        Assert.Equal(DecisionReasonCodes.NoGrant, engine.ResolveScope(Ask(Tikito, TikitoList)).Reason);
        Assert.Empty(engine.GetEffectivePermissions(Of(Tikito)).ConfiguredPermissions);
        Assert.Equal(tikitoGone.HrEffective, engine.GetEffectivePermissions(Of(Hr)).EffectivePermissions);
        Assert.Equal(tikitoGone.ChatEffective, engine.GetEffectivePermissions(Of(Chat)).EffectivePermissions);
        Assert.Equal(tikitoGone.CrmEffective, engine.GetEffectivePermissions(Of(Crm)).EffectivePermissions);
        Assert.True(engine.Person(User, OrgA, Hr, HrUpdate, Finance1).Allowed);
        Assert.True(engine.Decide(User, OrgA, Chat, ChatSend).Allowed);
        Assert.True(engine.Decide(User, OrgA, Crm, CrmRead).Allowed);
    }

    [Fact]
    public void A_key_of_one_product_asked_under_another_is_a_mismatch_in_every_pairing()
    {
        var engine = Persona().Engine();
        var keys = new Dictionary<string, string> { [Hr] = HrList, [Tikito] = TikitoRead, [Chat] = ChatSend, [Crm] = CrmRead };

        foreach (var (owner, key) in keys)
        {
            foreach (var product in keys.Keys.Where(candidate => candidate != owner))
            {
                Assert.Equal(DecisionReasonCodes.PermissionProductMismatch, engine.Decide(User, OrgA, product, key).Reason);
                Assert.Equal(DecisionReasonCodes.PermissionProductMismatch, engine.ResolveScope(Ask(product, key)).Reason);
            }
        }
    }
}
