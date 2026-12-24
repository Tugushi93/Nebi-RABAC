using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using static Nebi.Authorization.UnitTests.Engine.StandardRbacTests;

namespace Nebi.Authorization.UnitTests.Engine;

/// <summary>
/// Scope evaluation. Holding a permission key is never enough on its own for a scope-bearing
/// permission: the target has to fall inside the reach of a assignment that actually carries the key.
/// </summary>
public class ScopedRbacTests
{
    private readonly IAuthorizationDecisionService _engine = TestEngine.Create();

    [Fact]
    public void A_target_inside_the_scope_is_allowed()
    {
        // Nino manages HR in org-a, scoped to Finance. emp-a-finance-1 is in Finance.
        var result = _engine.Decide(
            Ask("user-nino", "org-a", "hr", "hr.employee.update", "Person", "emp-a-finance-1"));

        Assert.True(result.Allowed);
        Assert.Equal(["assignment-a-hr-manager"], result.Via);
    }

    [Fact]
    public void A_target_outside_the_scope_is_denied()
    {
        // The same permission, an IT employee. Holding the key reaches no further than the assignment.
        var result = _engine.Decide(
            Ask("user-nino", "org-a", "hr", "hr.employee.update", "Person", "emp-a-it-1"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    [Fact]
    public void A_permission_with_no_applicable_scope_is_denied()
    {
        // Tamar holds HR Manager through a assignment with no scope rows at all. The permission is
        // hers; the reach was never configured.
        var result = _engine.Decide(
            Ask("user-tamar", "org-a", "hr", "hr.employee.update", "Person", "emp-a-finance-1"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, result.Reason);
    }

    [Fact]
    public void A_scope_without_the_requested_permission_is_denied()
    {
        // Giorgi reaches the IT department, but his role is HR Viewer, which cannot update.
        var result = _engine.Decide(
            Ask("user-giorgi", "org-a", "hr", "hr.employee.update", "Person", "emp-a-it-1"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, result.Reason);
    }

    [Fact]
    public void A_permission_from_one_assignment_is_not_combined_with_a_scope_from_another()
    {
        // This is the case that distinguishes a correct engine from a plausible one.
        //
        // Zura holds two assignments in org-a / hr:
        //   assignment-a-hr-manager-unscoped  carries hr.employee.update, and has no scope rows
        //   assignment-a-hr-viewer            reaches the IT department, and does not carry update
        //
        // "Zura has update" and "Zura reaches emp-a-it-1" are both true, and together they are
        // not a permission anyone granted him. Only assignments carrying the key may contribute scope.
        var result = _engine.Decide(
            Ask("user-zura", "org-a", "hr", "hr.employee.update", "Person", "emp-a-it-1"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, result.Reason);
    }

    [Fact]
    public void The_same_user_is_still_allowed_where_one_assignment_carries_both()
    {
        // The counterpart to the case above: Zura's viewer assignment carries hr.employee.read and
        // reaches IT, so a read of an IT employee is allowed through that one assignment.
        var result = _engine.Decide(
            Ask("user-zura", "org-a", "hr", "hr.employee.read", "Person", "emp-a-it-1"));

        Assert.True(result.Allowed);
        Assert.Equal(["assignment-a-hr-viewer"], result.Via);
    }

    [Fact]
    public void A_target_in_another_organization_is_out_of_reach()
    {
        // Mariam reaches everyone in org-b. emp-a-finance-1 is in org-a.
        var result = _engine.Decide(
            Ask("user-mariam", "org-b", "hr", "hr.employee.update", "Person", "emp-a-finance-1"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    [Fact]
    public void A_named_person_scope_row_does_not_reach_across_organizations()
    {
        // Nino's reach is a department of her own organization, so a same-named department
        // elsewhere is not hers either.
        var result = _engine.Decide(
            Ask("user-nino", "org-a", "hr", "hr.employee.update", "Person", "emp-b-finance-1"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    [Fact]
    public void A_missing_target_is_denied()
    {
        var result = _engine.Decide(Ask("user-nino", "org-a", "hr", "hr.employee.update"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetMissing, result.Reason);
    }

    [Fact]
    public void A_target_that_does_not_exist_is_denied()
    {
        var result = _engine.Decide(
            Ask("user-nino", "org-a", "hr", "hr.employee.update", "Person", "emp-does-not-exist"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetMissing, result.Reason);
    }

    [Fact]
    public void A_target_of_the_wrong_dimension_is_denied()
    {
        // The proxy read Person from the manifest; a Brand identifier is not the target the
        // permission needs.
        var result = _engine.Decide(
            Ask("user-nino", "org-a", "hr", "hr.employee.update", "Brand", "brand-a-1"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetMissing, result.Reason);
    }

    [Fact]
    public void A_non_scoped_permission_in_a_scoped_product_needs_no_target()
    {
        var result = _engine.Decide(Ask("user-nino", "org-a", "hr", "hr.employee.list"));

        Assert.True(result.Allowed);
    }

    // ---- the individual scope kinds ------------------------------------------------------------

    [Fact]
    public void A_department_row_reaches_every_employee_of_that_department()
    {
        Assert.True(_engine.Decide(
            Ask("user-nino", "org-a", "hr", "hr.employee.update", "Person", "emp-a-finance-1")).Allowed);

        Assert.True(_engine.Decide(
            Ask("user-nino", "org-a", "hr", "hr.employee.update", "Person", "emp-a-finance-2")).Allowed);
    }

    [Fact]
    public void Several_rows_on_one_assignment_add_up()
    {
        // Giorgi's viewer assignment has a department row for IT and a person row for one named
        // Finance employee. Both reach; neither reaches further.
        Assert.True(_engine.Decide(
            Ask("user-giorgi", "org-a", "hr", "hr.employee.read", "Person", "emp-a-it-1")).Allowed);

        Assert.True(_engine.Decide(
            Ask("user-giorgi", "org-a", "hr", "hr.employee.read", "Person", "emp-a-finance-2")).Allowed);

        var other = _engine.Decide(
            Ask("user-giorgi", "org-a", "hr", "hr.employee.read", "Person", "emp-a-finance-1"));

        Assert.False(other.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, other.Reason);
    }

    [Fact]
    public void An_everyone_in_organization_row_reaches_the_whole_organization()
    {
        Assert.True(_engine.Decide(
            Ask("user-mariam", "org-b", "hr", "hr.employee.update", "Person", "emp-b-finance-1")).Allowed);
    }

    [Fact]
    public void A_self_row_reaches_only_the_caller()
    {
        var own = _engine.Decide(Ask("user-ilia", "org-a", "hr", "hr.employee.read", "Person", "emp-a-it-self"));
        var colleague = _engine.Decide(Ask("user-ilia", "org-a", "hr", "hr.employee.read", "Person", "emp-a-it-1"));

        Assert.True(own.Allowed);
        Assert.False(colleague.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, colleague.Reason);
    }

    // ---- the Brand dimension ---------------------------------------------------------------------

    [Fact]
    public void A_brand_row_reaches_the_named_brand_only()
    {
        var named = _engine.Decide(
            Ask("user-nino", "org-a", "hr", "hr.brand-report.read", "Brand", "brand-a-1"));

        var other = _engine.Decide(
            Ask("user-nino", "org-a", "hr", "hr.brand-report.read", "Brand", "brand-a-2"));

        Assert.True(named.Allowed);
        Assert.Equal(["assignment-a-hr-brand-reporting"], named.Via);

        Assert.False(other.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, other.Reason);
    }

    [Fact]
    public void An_all_brands_row_reaches_every_brand_of_the_assignment_organization()
    {
        var inOrganization = _engine.Decide(
            Ask("user-mariam", "org-b", "hr", "hr.brand-report.read", "Brand", "brand-b-1"));

        var elsewhere = _engine.Decide(
            Ask("user-mariam", "org-b", "hr", "hr.brand-report.read", "Brand", "brand-a-1"));

        Assert.True(inOrganization.Allowed);
        Assert.False(elsewhere.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, elsewhere.Reason);
    }
}
