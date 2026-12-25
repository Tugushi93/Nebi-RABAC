using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;


namespace Nebi.Authorization.UnitTests.Engine;

/// <summary>
/// User -&gt; Group -&gt; Role -&gt; Permission, in one organization and one product.
/// Every case runs against the real engine over the real seed.
/// </summary>
public class StandardRbacTests
{
    private readonly IAuthorizationDecisionService _engine = TestEngine.Create();

    [Fact]
    public void A_user_with_the_permission_is_allowed()
    {
        var result = _engine.Decide(Ask("user-dato", "org-a", "crm", "crm.customer.update"));

        Assert.True(result.Allowed);
        Assert.Equal(DecisionReasonCodes.Allowed, result.Reason);
        Assert.Contains("assignment-a-crm-admin", result.Via);
    }

    [Fact]
    public void A_user_without_the_permission_is_denied()
    {
        // Nino is a CRM Operator: list and read, not update.
        var result = _engine.Decide(Ask("user-nino", "org-a", "crm", "crm.customer.update"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, result.Reason);
    }

    [Fact]
    public void A_user_in_several_groups_draws_on_all_of_them()
    {
        // Dato is both a CRM Administrator and a CRM Operator in org-a. The permission he is
        // missing from one group is present in the other.
        var fromAdminGroup = _engine.Decide(Ask("user-dato", "org-a", "crm", "crm.customer.create"));
        var fromEitherGroup = _engine.Decide(Ask("user-dato", "org-a", "crm", "crm.customer.list"));

        Assert.True(fromAdminGroup.Allowed);
        Assert.Equal(["assignment-a-crm-admin"], fromAdminGroup.Via);

        Assert.True(fromEitherGroup.Allowed);
    }

    [Fact]
    public void A_group_holding_several_roles_grants_all_of_their_permissions()
    {
        // HR Managers (A) holds both HR Manager and HR Brand Reporting; profile.read is the unscoped key of the first.
        var fromManagerRole = _engine.Decide(Ask("user-nino", "org-a", "hr", "hr.profile.read"));
        var fromBrandRole = _engine.Decide(
            Ask("user-nino", "org-a", "hr", "hr.brand-report.read", "Brand", "brand-a-1"));

        Assert.True(fromManagerRole.Allowed);
        Assert.True(fromBrandRole.Allowed);
    }

    [Fact]
    public void A_role_holding_several_permissions_grants_each_of_them()
    {
        string[] permissions = ["crm.customer.list", "crm.customer.read", "crm.customer.create", "crm.customer.update"];

        Assert.All(permissions, permission =>
            Assert.True(_engine.Decide(Ask("user-dato", "org-a", "crm", permission)).Allowed));
    }

    [Fact]
    public void A_user_acting_in_an_organization_they_do_not_belong_to_is_denied()
    {
        var result = _engine.Decide(Ask("user-nino", "org-b", "crm", "crm.customer.list"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.OrganizationNotAMember, result.Reason);
    }

    [Fact]
    public void A_permission_held_in_one_organization_is_not_held_in_another()
    {
        // Giorgi belongs to both organizations but has groups only in org-a.
        var inOrgA = _engine.Decide(Ask("user-giorgi", "org-a", "hr", "hr.employee.read", "Person", "emp-a-it-1"));
        var inOrgB = _engine.Decide(Ask("user-giorgi", "org-b", "hr", "hr.employee.read", "Person", "emp-b-finance-1"));

        Assert.True(inOrgA.Allowed);
        Assert.False(inOrgB.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, inOrgB.Reason);
    }

    [Fact]
    public void A_permission_held_in_one_product_is_not_held_in_another()
    {
        // Giorgi has HR groups in org-a and no CRM groups at all.
        var inHr = _engine.Decide(Ask("user-giorgi", "org-a", "hr", "hr.profile.read"));
        var inCrm = _engine.Decide(Ask("user-giorgi", "org-a", "crm", "crm.customer.list"));

        Assert.True(inHr.Allowed);
        Assert.False(inCrm.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, inCrm.Reason);
    }

    [Fact]
    public void An_unknown_user_is_denied()
    {
        var result = _engine.Decide(Ask("user-nobody", "org-a", "crm", "crm.customer.list"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.UnknownUser, result.Reason);
    }

    [Fact]
    public void An_unknown_permission_is_denied()
    {
        var result = _engine.Decide(Ask("user-dato", "org-a", "crm", "crm.customer.annihilate"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.UnknownPermission, result.Reason);
    }

    [Fact]
    public void A_permission_retired_from_the_catalog_is_unknown()
    {
        var result = _engine.Decide(Ask("user-nino", "org-a", "hr", "hr.employee.delete", "Person", "emp-a-finance-1"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.UnknownPermission, result.Reason);
    }

    [Fact]
    public void A_disabled_user_is_denied_even_holding_a_complete_grant()
    {
        // Ana holds HR Manager in org-a, scoped to Finance, and emp-a-finance-1 is in Finance.
        // Everything except her own status says allow.
        var result = _engine.Decide(Ask("user-ana", "org-a", "hr", "hr.employee.update", "Person", "emp-a-finance-1"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.UserDisabled, result.Reason);
    }

    [Fact]
    public void A_membership_that_exists_but_is_switched_off_is_not_membership()
    {
        var result = _engine.Decide(Ask("user-levan", "org-b", "crm", "crm.customer.list"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.OrganizationNotAMember, result.Reason);
    }

    [Fact]
    public void A_member_with_no_groups_is_denied()
    {
        var result = _engine.Decide(Ask("user-levan", "org-a", "crm", "crm.customer.list"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, result.Reason);
    }

    [Fact]
    public void An_unknown_organization_is_denied()
    {
        var result = _engine.Decide(Ask("user-dato", "org-nowhere", "crm", "crm.customer.list"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.UnknownOrganization, result.Reason);
    }

    [Fact]
    public void A_disabled_organization_is_denied()
    {
        var result = _engine.Decide(Ask("user-dato", "org-c", "crm", "crm.customer.list"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.OrganizationDisabled, result.Reason);
    }

    [Fact]
    public void An_unknown_product_is_denied()
    {
        var result = _engine.Decide(Ask("user-dato", "org-a", "billing", "crm.customer.list"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.UnknownProduct, result.Reason);
    }

    [Fact]
    public void A_disabled_product_is_denied()
    {
        var result = _engine.Decide(Ask("user-dato", "org-a", "legacy", "legacy.report.read"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.ProductInactive, result.Reason);
    }

    [Fact]
    public void A_permission_belonging_to_another_product_is_denied()
    {
        // A real key, asked about under the wrong product. Honouring it would let a permission
        // granted in HR be spent in CRM.
        var result = _engine.Decide(Ask("user-nino", "org-a", "crm", "hr.employee.list"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.PermissionProductMismatch, result.Reason);
    }

    internal static AuthorizationDecisionInput Ask(
        string userId,
        string organizationId,
        string productId,
        string permissionKey,
        string? targetType = null,
        string? targetId = null) => new()
        {
            UserId = userId,
            OrganizationId = organizationId,
            ProductId = productId,
            PermissionKey = permissionKey,
            TargetType = targetType,
            TargetId = targetId
        };
}
