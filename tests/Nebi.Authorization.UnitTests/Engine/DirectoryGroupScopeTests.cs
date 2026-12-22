using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using static Nebi.Authorization.UnitTests.Engine.StandardRbacTests;

namespace Nebi.Authorization.UnitTests.Engine;

/// <summary>
/// Organizational structure, as it actually reaches the engine.
/// </summary>
/// <remarks>
/// <para>
/// Every case here goes through one mechanism: is this employee a member of this Directory
/// Group. An ad-hoc group, a single unit, and a unit together with everything beneath it differ
/// only in which prepared group the scope row names. The engine cannot tell them apart, which is
/// the point — it never walks a hierarchy and so can never disagree with the directory about the
/// shape of one.
/// </para>
/// <para>
/// The pair of Engineering tests is the one that matters. The same employee, the same permission,
/// the same scope kind: reachable through the group the directory expanded, not reachable through
/// the group it did not.
/// </para>
/// </remarks>
public class DirectoryGroupScopeTests
{
    private readonly IAuthorizationDecisionService _engine = TestEngine.Create();

    // ---- a unit, and a unit with its descendants ------------------------------------------------

    [Fact]
    public void A_unit_scope_reaches_the_units_own_people()
    {
        // Rusudan's grant names dg-a-engineering: Engineering's own members.
        var result = _engine.Decide(
            Ask("user-rusudan", "org-a", "hr", "hr.employee.update", "Person", "emp-a-eng-1"));

        Assert.True(result.Allowed);
        Assert.Equal(["grant-a-hr-eng-unit"], result.Via);
    }

    [Fact]
    public void A_unit_scope_does_not_reach_a_child_unit()
    {
        // emp-a-platform-1 sits in Platform, beneath Engineering. The directory did not put them
        // in dg-a-engineering, so this scope does not reach them.
        var result = _engine.Decide(
            Ask("user-rusudan", "org-a", "hr", "hr.employee.update", "Person", "emp-a-platform-1"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    [Fact]
    public void A_unit_with_descendants_scope_reaches_the_child_unit()
    {
        // Vano's grant names dg-a-engineering-tree, which the directory expanded to include
        // Platform. Same kind of row, different prepared group.
        var result = _engine.Decide(
            Ask("user-vano", "org-a", "hr", "hr.employee.update", "Person", "emp-a-platform-1"));

        Assert.True(result.Allowed);
        Assert.Equal(["grant-a-hr-eng-tree"], result.Via);
    }

    [Fact]
    public void A_unit_with_descendants_scope_also_reaches_the_parent_units_people()
    {
        var result = _engine.Decide(
            Ask("user-vano", "org-a", "hr", "hr.employee.update", "Person", "emp-a-eng-1"));

        Assert.True(result.Allowed);
    }

    [Fact]
    public void Neither_engineering_scope_reaches_outside_the_subtree()
    {
        foreach (var actor in new[] { "user-rusudan", "user-vano" })
        {
            var result = _engine.Decide(
                Ask(actor, "org-a", "hr", "hr.employee.update", "Person", "emp-a-finance-1"));

            Assert.False(result.Allowed);
            Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
        }
    }

    // ---- a group that is not a unit ---------------------------------------------------------------

    [Fact]
    public void A_group_scope_reaches_its_members_across_units()
    {
        // dg-a-leadership is not a unit: it holds one person from Finance and one from IT.
        var finance = _engine.Decide(
            Ask("user-mindia", "org-a", "hr", "hr.employee.update", "Person", "emp-a-finance-1"));

        var it = _engine.Decide(
            Ask("user-mindia", "org-a", "hr", "hr.employee.update", "Person", "emp-a-it-1"));

        Assert.True(finance.Allowed);
        Assert.True(it.Allowed);
        Assert.Equal(["grant-a-hr-leadership"], finance.Via);
    }

    [Fact]
    public void A_group_scope_does_not_reach_a_non_member_of_the_same_unit()
    {
        // emp-a-finance-2 is in Finance with emp-a-finance-1, but not in the leadership circle.
        // Membership of the named group is the whole test; sharing a unit is irrelevant.
        var result = _engine.Decide(
            Ask("user-mindia", "org-a", "hr", "hr.employee.update", "Person", "emp-a-finance-2"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    // ---- HolderGroup --------------------------------------------------------------------------------

    [Fact]
    public void HolderGroup_reaches_people_who_share_a_group_with_the_holder()
    {
        // Nodar is emp-a-eng-lead, published in dg-a-engineering. emp-a-eng-1 is in it too.
        var result = _engine.Decide(
            Ask("user-nodar", "org-a", "hr", "hr.employee.update", "Person", "emp-a-eng-1"));

        Assert.True(result.Allowed);
        Assert.Equal(["grant-a-hr-holder"], result.Via);
    }

    [Fact]
    public void HolderGroup_follows_every_group_the_holder_is_published_in()
    {
        // Nodar is also in dg-a-engineering-tree, so Platform's people share a group with him.
        var result = _engine.Decide(
            Ask("user-nodar", "org-a", "hr", "hr.employee.update", "Person", "emp-a-platform-1"));

        Assert.True(result.Allowed);
    }

    [Fact]
    public void HolderGroup_does_not_reach_someone_sharing_no_group_with_the_holder()
    {
        var result = _engine.Decide(
            Ask("user-nodar", "org-a", "hr", "hr.employee.update", "Person", "emp-a-finance-1"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    [Fact]
    public void HolderGroup_reaches_nobody_when_the_holder_has_no_employee_record()
    {
        // The relation is resolved through the caller's own employee record. Without one the
        // caller is in no unit, so the row reaches nothing rather than everything.
        var engine = TestEngine.Create();

        var result = engine.Decide(
            Ask("user-tamar", "org-a", "hr", "hr.employee.update", "Person", "emp-a-eng-1"));

        Assert.False(result.Allowed);
    }

    // ---- Self ---------------------------------------------------------------------------------------

    [Fact]
    public void Self_scope_reaches_the_callers_own_record()
    {
        // Ilia's grant is scoped to Self, and emp-a-it-self carries his user id.
        var result = _engine.Decide(
            Ask("user-ilia", "org-a", "hr", "hr.employee.read", "Person", "emp-a-it-self"));

        Assert.True(result.Allowed);
        Assert.Equal(["grant-a-hr-self"], result.Via);
    }

    [Fact]
    public void Self_scope_reaches_nobody_else()
    {
        // A colleague in the same unit. Self is the narrowest reach there is.
        var result = _engine.Decide(
            Ask("user-ilia", "org-a", "hr", "hr.employee.read", "Person", "emp-a-it-1"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    // ---- the behaviour the Department kind used to provide ------------------------------------------

    [Fact]
    public void The_finance_reach_that_used_to_be_a_department_row_is_unchanged()
    {
        // Nino's grant now names dg-a-finance instead of dept-a-finance. Same two decisions.
        var inside = _engine.Decide(
            Ask("user-nino", "org-a", "hr", "hr.employee.update", "Person", "emp-a-finance-1"));

        var outside = _engine.Decide(
            Ask("user-nino", "org-a", "hr", "hr.employee.update", "Person", "emp-a-it-1"));

        Assert.True(inside.Allowed);
        Assert.Equal(["grant-a-hr-manager"], inside.Via);

        Assert.False(outside.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, outside.Reason);
    }

    [Fact]
    public void A_directory_group_scope_still_cannot_cross_an_organization()
    {
        // The target check runs before any row is read, so a group-based row is no more able to
        // reach another organization than a person-based one was.
        var result = _engine.Decide(
            Ask("user-nino", "org-a", "hr", "hr.employee.update", "Person", "emp-b-finance-1"));

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }
}
