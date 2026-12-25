using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.HR.Core.Application.Features.Assignments.CreateAssignment;
using Nebi.AccessManagement.HR.Core.Application.Features.Assignments.RemoveAssignment;
using Nebi.AccessManagement.HR.Core.Application.Features.GroupMembers.AddGroupMember;
using Nebi.AccessManagement.HR.Core.Application.Features.Groups.CreateGroup;
using Nebi.AccessManagement.HR.Core.Application.Features.Roles.CreateRole;
using Nebi.AccessManagement.HR.Core.Application.Features.Scopes.ConfigureAssignmentScope;
using Nebi.AccessManagement.HR.Core.Application.Features.Scopes.RemoveAssignmentScope;
using Nebi.AccessManagement.HR.UnitTests.Fixtures;
using Nebi.Authorization.Common.Errors;

namespace Nebi.AccessManagement.HR.UnitTests.Application.Features.Scopes;

/// <summary>
/// The permission and the reach must come from the same assignment.
/// </summary>
/// <remarks>
/// A user in two groups holds two assignments. The engine must never take the permission of one
/// and the scope of the other: that would let a key reach every target any of the user's other
/// assignments happen to reach. Each test configures the two halves through HR's own use cases
/// and then asks the real engine, so the invariant is proved against the configuration an
/// administrator would actually produce.
/// </remarks>
public class SameAssignmentInvariantTests
{
    private const string Subject = "user-bidzina";

    /// <summary>
    /// Bidzina in two groups: one carrying hr.employee.update reaching Finance, one carrying
    /// hr.employee.read reaching Engineering.
    /// </summary>
    private static HrTestHost TwoAssignments()
    {
        var host = new HrTestHost();
        var context = HrTestHost.Context();

        Assert.True(host.Handler<CreateRoleHandler>().Handle(context, new CreateRoleCommand("Updater", "role-updater", ["hr.employee.update"])).Succeeded);
        Assert.True(host.Handler<CreateRoleHandler>().Handle(context, new CreateRoleCommand("Reader", "role-reader", ["hr.employee.read"])).Succeeded);

        Assert.True(host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Finance updaters", "grp-finance-updaters")).Succeeded);
        Assert.True(host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Engineering readers", "grp-eng-readers")).Succeeded);

        Assert.True(host.Handler<CreateAssignmentHandler>().Handle(context, "grp-finance-updaters", new CreateAssignmentCommand("role-updater", "assignment-a")).Succeeded);
        Assert.True(host.Handler<CreateAssignmentHandler>().Handle(context, "grp-eng-readers", new CreateAssignmentCommand("role-reader", "assignment-b")).Succeeded);

        Assert.True(host.Handler<ConfigureAssignmentScopeHandler>().Handle(context, "assignment-a", new ConfigureAssignmentScopeCommand([new ScopeRowRequest("DirectoryGroup", "dg-a-finance")])).Succeeded);
        Assert.True(host.Handler<ConfigureAssignmentScopeHandler>().Handle(context, "assignment-b", new ConfigureAssignmentScopeCommand([new ScopeRowRequest("DirectoryGroup", "dg-a-engineering")])).Succeeded);

        Assert.True(host.Handler<AddGroupMemberHandler>().Handle(context, "grp-finance-updaters", Subject).Succeeded);
        Assert.True(host.Handler<AddGroupMemberHandler>().Handle(context, "grp-eng-readers", Subject).Succeeded);

        return host;
    }

    [Fact]
    public void Each_permission_reaches_only_through_the_assignment_that_carries_it()
    {
        using var host = TwoAssignments();

        var updateFinance = host.Decide(Subject, "hr.employee.update", target: "emp-a-finance-1");
        var readEngineering = host.Decide(Subject, "hr.employee.read", target: "emp-a-eng-1");
        var updateEngineering = host.Decide(Subject, "hr.employee.update", target: "emp-a-eng-1");
        var readFinance = host.Decide(Subject, "hr.employee.read", target: "emp-a-finance-1");

        Assert.True(updateFinance.Allowed);
        Assert.Equal(["assignment-a"], updateFinance.Via);

        Assert.True(readEngineering.Allowed);
        Assert.Equal(["assignment-b"], readEngineering.Via);

        Assert.False(updateEngineering.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, updateEngineering.Reason);

        Assert.False(readFinance.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, readFinance.Reason);
    }

    [Fact]
    public void A_scope_on_an_unrelated_assignment_does_not_rescue_a_missing_one()
    {
        // Assignment A loses its reach. Its permission must not borrow Assignment B's.
        using var host = TwoAssignments();

        Assert.True(host.Handler<RemoveAssignmentScopeHandler>().Handle(HrTestHost.Context(), "assignment-a").Succeeded);

        var finance = host.Decide(Subject, "hr.employee.update", target: "emp-a-finance-1");
        var engineering = host.Decide(Subject, "hr.employee.update", target: "emp-a-eng-1");

        Assert.Equal(DecisionReasonCodes.NoScopeRow, finance.Reason);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, engineering.Reason);

        // B is untouched.
        Assert.True(host.Decide(Subject, "hr.employee.read", target: "emp-a-eng-1").Allowed);
    }

    [Fact]
    public void Removing_the_only_valid_assignment_for_a_key_removes_the_key()
    {
        using var host = TwoAssignments();

        Assert.True(host.Handler<RemoveAssignmentHandler>().Handle(HrTestHost.Context(), "grp-finance-updaters", "role-updater").Succeeded);

        var update = host.Decide(Subject, "hr.employee.update", target: "emp-a-finance-1");
        Assert.False(update.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, update.Reason);

        Assert.True(host.Decide(Subject, "hr.employee.read", target: "emp-a-eng-1").Allowed);
    }

    [Fact]
    public void The_same_key_through_two_assignments_reaches_the_union_and_names_the_right_one()
    {
        // A third assignment carrying hr.employee.update again, reaching IT. Update now reaches
        // Finance through A and IT through C, and still not Engineering.
        using var host = TwoAssignments();
        var context = HrTestHost.Context();

        Assert.True(host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("IT updaters", "grp-it-updaters")).Succeeded);
        Assert.True(host.Handler<CreateAssignmentHandler>().Handle(context, "grp-it-updaters", new CreateAssignmentCommand("role-updater", "assignment-c")).Succeeded);
        Assert.True(host.Handler<ConfigureAssignmentScopeHandler>().Handle(context, "assignment-c", new ConfigureAssignmentScopeCommand([new ScopeRowRequest("DirectoryGroup", "dg-a-it")])).Succeeded);
        Assert.True(host.Handler<AddGroupMemberHandler>().Handle(context, "grp-it-updaters", Subject).Succeeded);

        var finance = host.Decide(Subject, "hr.employee.update", target: "emp-a-finance-1");
        var it = host.Decide(Subject, "hr.employee.update", target: "emp-a-it-1");
        var engineering = host.Decide(Subject, "hr.employee.update", target: "emp-a-eng-1");

        Assert.Equal(["assignment-a"], finance.Via);
        Assert.Equal(["assignment-c"], it.Via);
        Assert.False(engineering.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engineering.Reason);
    }

    [Fact]
    public void One_valid_and_one_invalid_assignment_for_the_same_key_yield_the_valid_one()
    {
        // Assignment C carries update but was never given a reach. It neither helps nor hurts A.
        using var host = TwoAssignments();
        var context = HrTestHost.Context();

        Assert.True(host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Unscoped updaters", "grp-unscoped")).Succeeded);
        Assert.True(host.Handler<CreateAssignmentHandler>().Handle(context, "grp-unscoped", new CreateAssignmentCommand("role-updater", "assignment-c")).Succeeded);
        Assert.True(host.Handler<AddGroupMemberHandler>().Handle(context, "grp-unscoped", Subject).Succeeded);

        var finance = host.Decide(Subject, "hr.employee.update", target: "emp-a-finance-1");
        Assert.True(finance.Allowed);
        Assert.Equal(["assignment-a"], finance.Via);

        var engineering = host.Decide(Subject, "hr.employee.update", target: "emp-a-eng-1");
        Assert.False(engineering.Allowed);
    }

    [Fact]
    public void Overlapping_scopes_on_different_assignments_do_not_merge_their_permissions()
    {
        // Both assignments reach Finance now. Read still comes only from B and update only from A.
        using var host = TwoAssignments();

        Assert.True(host.Handler<ConfigureAssignmentScopeHandler>().Handle(
            HrTestHost.Context(), "assignment-b",
            new ConfigureAssignmentScopeCommand([new ScopeRowRequest("DirectoryGroup", "dg-a-engineering"), new ScopeRowRequest("DirectoryGroup", "dg-a-finance")])).Succeeded);

        Assert.Equal(["assignment-a"], host.Decide(Subject, "hr.employee.update", target: "emp-a-finance-1").Via);
        Assert.Equal(["assignment-b"], host.Decide(Subject, "hr.employee.read", target: "emp-a-finance-1").Via);
        Assert.False(host.Decide(Subject, "hr.employee.update", target: "emp-a-eng-1").Allowed);
    }

    [Fact]
    public void The_seeded_case_holds_too()
    {
        // Zura holds hr.employee.update unscoped through one group and hr.employee.read scoped to
        // IT through another. Neither half may complete the other.
        using var host = new HrTestHost();

        Assert.Equal(DecisionReasonCodes.NoScopeRow, host.Decide("user-zura", "hr.employee.update", target: "emp-a-it-1").Reason);
        Assert.True(host.Decide("user-zura", "hr.employee.read", target: "emp-a-it-1").Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, host.Decide("user-zura", "hr.employee.read", target: "emp-a-eng-1").Reason);
    }

    [Fact]
    public void A_scope_held_without_the_permission_grants_nothing()
    {
        // Ilia reaches only himself, and holds no update key at all.
        using var host = new HrTestHost();

        var update = host.Decide("user-ilia", "hr.employee.update", target: "emp-a-it-self");

        Assert.False(update.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, update.Reason);
        Assert.True(host.Decide("user-ilia", "hr.employee.read", target: "emp-a-it-self").Allowed);
    }
}
