using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.UnitTests.Builders;
using static Nebi.Authorization.UnitTests.Builders.Scenarios;

namespace Nebi.Authorization.UnitTests.Matrix;

/// <summary>
/// Collection-level questions, as the engine actually supports them.
/// </summary>
/// <remarks>
/// <para>
/// The engine knows one shape of question: may this user exercise this key, optionally on this
/// one target. A collection permission is a key with no dimension — <c>hr.employee.list</c> —
/// decided without a target. There is no "list within this reach" question: the engine returns
/// no filter, no set of reachable identifiers, and never evaluates a collection against a
/// reach. Which records a listing then shows is the product service's responsibility, decided
/// by asking the per-record key for each record or by its own filtering, and is <b>not</b>
/// proved by anything here.
/// </para>
/// </remarks>
public class CollectionAuthorizationTests
{
    [Fact]
    public void A_list_permission_is_decided_without_a_target()
    {
        var result = HrScenario().Assign("asg", "grp-a-managers", "role-a-manager").Engine().Decide(Manager, OrgA, Hr, EmployeeList);

        Assert.True(result.Allowed);
        Assert.Equal(["asg"], result.Via);
    }

    [Fact]
    public void A_list_permission_is_not_restricted_by_a_reach_on_the_same_assignment()
    {
        // The reach is Finance only. Listing is allowed all the same: the engine does not narrow
        // a collection, it only answers whether the collection may be listed at all.
        var engine = HrScenario().Assign("asg", "grp-a-managers", "role-a-manager", GroupRow(DgFinance)).Engine();

        Assert.True(engine.Decide(Manager, OrgA, Hr, EmployeeList).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Manager, OrgA, Hr, EmployeeRead, Eng1).Reason);
    }

    [Fact]
    public void A_list_permission_covering_several_units_or_brands_is_still_one_untargeted_allow()
    {
        var engine = HrScenario()
            .Assign("asg", "grp-a-managers", "role-a-manager", GroupRow(DgFinance), GroupRow(DgSales))
            .RolePermission("role-a-manager", BrandReportRead)
            .Scope("asg", Nebi.Authorization.Features.Decide.ScopeKind.AllBrandsOfOrganization)
            .Engine();

        var result = engine.Decide(Manager, OrgA, Hr, EmployeeList);

        Assert.True(result.Allowed);
        Assert.Equal(["asg"], result.Via);
    }

    [Fact]
    public void A_list_permission_with_no_matching_resources_is_decided_the_same_way()
    {
        // Nobody is in the reach and the organization has no employees at all: the engine has no
        // opinion on emptiness. The listing is allowed; it will be empty when the product filters.
        var engine = HrScenario()
            .Assign("asg", "grp-a-managers", "role-a-manager", GroupRow(DgEmpty))
            .Engine();

        Assert.True(engine.Decide(Manager, OrgA, Hr, EmployeeList).Allowed);
    }

    [Fact]
    public void A_list_permission_is_revoked_with_the_permission_and_with_the_membership()
    {
        var withoutPermission = HrScenario().Assign("asg", "grp-a-managers", "role-a-manager").RemoveRolePermission("role-a-manager", EmployeeList).Engine();
        Assert.Equal(DecisionReasonCodes.NoGrant, withoutPermission.Decide(Manager, OrgA, Hr, EmployeeList).Reason);

        var withoutMembership = HrScenario().Assign("asg", "grp-a-managers", "role-a-manager").RemoveGroupMember("grp-a-managers", Manager).Engine();
        Assert.Equal(DecisionReasonCodes.NoGrant, withoutMembership.Decide(Manager, OrgA, Hr, EmployeeList).Reason);
    }

    [Fact]
    public void A_list_permission_does_not_cross_the_organization()
    {
        var engine = HrScenario().Assign("asg", "grp-a-managers", "role-a-manager").Member(Manager, OrgB).Engine();

        Assert.True(engine.Decide(Manager, OrgA, Hr, EmployeeList).Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, engine.Decide(Manager, OrgB, Hr, EmployeeList).Reason);
    }

    [Fact]
    public void A_scoped_key_asked_as_a_collection_is_refused_rather_than_answered_for_everyone()
    {
        // There is no way to ask "may update any employee". A per-record key without a record is
        // a missing target, whatever the reach — so no product can mistake it for a bulk allow.
        var engine = HrScenario().Assign("asg", "grp-a-managers", "role-a-manager", Everyone).Engine();

        var result = engine.Decide(Manager, OrgA, Hr, EmployeeUpdate);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetMissing, result.Reason);
    }

    [Fact]
    public void An_allowed_collection_decision_does_not_imply_any_single_record_is_in_reach()
    {
        var engine = HrScenario().Assign("asg", "grp-a-managers", "role-a-manager", GroupRow(DgEmpty)).Engine();

        Assert.True(engine.Decide(Manager, OrgA, Hr, EmployeeList).Allowed);

        foreach (var employee in new[] { Finance1, Eng1, Sales1 })
        {
            Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Person(Manager, OrgA, Hr, EmployeeRead, employee).Reason);
        }
    }
}
