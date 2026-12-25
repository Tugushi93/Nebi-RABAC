using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.UnitTests.Builders;
using static Nebi.Authorization.UnitTests.Builders.Scenarios;

namespace Nebi.Authorization.UnitTests.Matrix;

/// <summary>
/// Standard RBAC — User → Group → Role → Permission with no scope — over controlled
/// configurations: every multiplicity of groups and roles, every way a chain can be incomplete,
/// and every removal an administrator can make.
/// </summary>
/// <remarks>
/// Removal is expressed as the configuration an administrator's removal leaves behind. The
/// dynamic form of the same changes, committed through the store over HTTP, is proved by the
/// business suite; here the question is only what the engine decides over each resulting state.
/// </remarks>
public class StandardRbacMatrixTests
{
    // ---- multiplicities --------------------------------------------------------------------------------

    [Fact]
    public void One_group_and_one_role_grants_exactly_the_roles_permissions()
    {
        var engine = Standard().Engine();

        var read = engine.Decide(Alice, OrgA, Crm, CrmRead);
        var update = engine.Decide(Alice, OrgA, Crm, CrmUpdate);

        Assert.True(read.Allowed);
        Assert.Equal(["asg-a-readers"], read.Via);
        Assert.False(update.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, update.Reason);
    }

    [Fact]
    public void One_group_with_several_roles_grants_the_union_of_their_permissions()
    {
        var engine = Standard()
            .Assign("asg-a-readers-editor", "grp-a-readers", "role-a-editor")
            .Engine();

        var update = engine.Decide(Alice, OrgA, Crm, CrmUpdate);
        var read = engine.Decide(Alice, OrgA, Crm, CrmRead);

        Assert.True(update.Allowed);
        Assert.Equal(["asg-a-readers-editor"], update.Via);

        // Read is carried by both assignments, and both are reported.
        Assert.True(read.Allowed);
        Assert.Equal(["asg-a-readers", "asg-a-readers-editor"], read.Via.OrderBy(id => id, StringComparer.Ordinal));
    }

    [Fact]
    public void Several_groups_holding_one_role_grant_it_once_each()
    {
        var engine = Standard()
            .Group("grp-a-second", OrgA, Crm, Alice)
            .Assign("asg-a-second", "grp-a-second", "role-a-reader")
            .Engine();

        var result = engine.Decide(Alice, OrgA, Crm, CrmRead);

        Assert.True(result.Allowed);
        Assert.Equal(["asg-a-readers", "asg-a-second"], result.Via.OrderBy(id => id, StringComparer.Ordinal));
    }

    [Fact]
    public void Several_groups_with_several_roles_grant_every_permission_any_of_them_carries()
    {
        var engine = Standard()
            .GroupMember("grp-a-editors", Alice)
            .Assign("asg-a-editors", "grp-a-editors", "role-a-editor")
            .GroupMember("grp-a-chat", Alice)
            .Assign("asg-a-chat", "grp-a-chat", "role-a-chat")
            .Engine();

        Assert.True(engine.Decide(Alice, OrgA, Crm, CrmRead).Allowed);
        Assert.True(engine.Decide(Alice, OrgA, Crm, CrmUpdate).Allowed);
        Assert.True(engine.Decide(Alice, OrgA, Chat, ChatSend).Allowed);

        // And the chat grant says nothing about CRM, nor the CRM grants about chat.
        Assert.Equal(DecisionReasonCodes.PermissionProductMismatch, engine.Decide(Alice, OrgA, Crm, ChatSend).Reason);
        Assert.Equal(DecisionReasonCodes.PermissionProductMismatch, engine.Decide(Alice, OrgA, Chat, CrmRead).Reason);
    }

    [Fact]
    public void The_same_permission_through_several_groups_is_one_allow_naming_every_grant()
    {
        var engine = Standard()
            .Group("grp-a-also-readers", OrgA, Crm, Alice)
            .Assign("asg-a-also", "grp-a-also-readers", "role-a-reader")
            .Engine();

        var result = engine.Decide(Alice, OrgA, Crm, CrmRead);

        Assert.True(result.Allowed);
        Assert.Equal(2, result.Via.Count);
        Assert.Equal(DecisionReasonCodes.Allowed, result.Reason);
    }

    [Fact]
    public void The_same_permission_through_several_roles_of_one_group_is_one_allow()
    {
        var engine = Standard()
            .Role("role-a-reader-too", OrgA, Crm, CrmRead)
            .Assign("asg-a-reader-too", "grp-a-readers", "role-a-reader-too")
            .Engine();

        var result = engine.Decide(Alice, OrgA, Crm, CrmRead);

        Assert.True(result.Allowed);
        Assert.Equal(["asg-a-reader-too", "asg-a-readers"], result.Via.OrderBy(id => id, StringComparer.Ordinal));
    }

    [Fact]
    public void A_role_with_several_permissions_grants_each_and_only_those()
    {
        var engine = Standard()
            .Permission("crm.customer.delete", Crm)
            .GroupMember("grp-a-editors", Bob)
            .Assign("asg-a-editors", "grp-a-editors", "role-a-editor")
            .Engine();

        Assert.True(engine.Decide(Bob, OrgA, Crm, CrmRead).Allowed);
        Assert.True(engine.Decide(Bob, OrgA, Crm, CrmUpdate).Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, engine.Decide(Bob, OrgA, Crm, "crm.customer.delete").Reason);
    }

    // ---- incomplete chains ------------------------------------------------------------------------------

    [Fact]
    public void A_role_without_permissions_grants_nothing()
    {
        var result = Standard()
            .Role("role-a-empty", OrgA, Crm)
            .Assign("asg-a-empty", "grp-a-readers", "role-a-empty")
            .Engine().Decide(Alice, OrgA, Crm, CrmUpdate);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, result.Reason);
    }

    [Fact]
    public void A_group_without_roles_grants_nothing()
    {
        var result = Standard().Group("grp-a-roleless", OrgA, Crm, Bob).Engine().Decide(Bob, OrgA, Crm, CrmRead);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, result.Reason);
    }

    [Fact]
    public void A_group_without_members_grants_nobody_anything()
    {
        // grp-a-editors holds the editor role and has no members: nobody updates.
        var engine = Standard().Assign("asg-a-editors", "grp-a-editors", "role-a-editor").Engine();

        foreach (var user in new[] { Alice, Bob })
        {
            Assert.Equal(DecisionReasonCodes.NoGrant, engine.Decide(user, OrgA, Crm, CrmUpdate).Reason);
        }
    }

    [Fact]
    public void An_assignment_without_the_requested_permission_is_not_a_grant_of_it()
    {
        var result = Standard().Engine().Decide(Alice, OrgA, Crm, CrmUpdate);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, result.Reason);
        Assert.Empty(result.Via);
    }

    [Fact]
    public void An_assignment_whose_role_no_longer_exists_grants_nothing()
    {
        // The store refuses an assignment that names a missing role, so the state reachable is
        // the one an administrator's role deletion leaves: the assignment is gone with it.
        var result = Standard().RemoveRole("role-a-reader").Engine().Decide(Alice, OrgA, Crm, CrmRead);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, result.Reason);
    }

    [Fact]
    public void An_unknown_permission_is_refused_whatever_the_user_holds()
    {
        var result = Standard().Engine().Decide(Alice, OrgA, Crm, "crm.customer.teleport");

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.UnknownPermission, result.Reason);
    }

    [Fact]
    public void A_valid_permission_is_not_granted_by_unrelated_assignments()
    {
        // Alice holds the chat role too. It carries nothing about CRM updates.
        var result = Standard()
            .GroupMember("grp-a-chat", Alice)
            .Assign("asg-a-chat", "grp-a-chat", "role-a-chat")
            .Engine().Decide(Alice, OrgA, Crm, CrmUpdate);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, result.Reason);
        Assert.Empty(result.Via);
    }

    // ---- removals ------------------------------------------------------------------------------------------

    [Fact]
    public void Removing_one_of_several_valid_assignments_keeps_access_through_the_other()
    {
        var builder = Standard()
            .Group("grp-a-second", OrgA, Crm, Alice)
            .Assign("asg-a-second", "grp-a-second", "role-a-reader");

        Assert.Equal(2, builder.Engine().Decide(Alice, OrgA, Crm, CrmRead).Via.Count);

        var after = builder.RemoveAssignment("asg-a-readers").Engine().Decide(Alice, OrgA, Crm, CrmRead);

        Assert.True(after.Allowed);
        Assert.Equal(["asg-a-second"], after.Via);
    }

    [Fact]
    public void Removing_the_final_valid_assignment_revokes_access()
    {
        var result = Standard().RemoveAssignment("asg-a-readers").Engine().Decide(Alice, OrgA, Crm, CrmRead);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, result.Reason);
    }

    [Fact]
    public void Removing_one_of_several_group_memberships_keeps_access_through_the_other()
    {
        var builder = Standard()
            .Group("grp-a-second", OrgA, Crm, Alice)
            .Assign("asg-a-second", "grp-a-second", "role-a-reader")
            .RemoveGroupMember("grp-a-readers", Alice);

        var result = builder.Engine().Decide(Alice, OrgA, Crm, CrmRead);

        Assert.True(result.Allowed);
        Assert.Equal(["asg-a-second"], result.Via);
    }

    [Fact]
    public void Removing_the_final_relevant_group_membership_revokes_access()
    {
        var result = Standard().RemoveGroupMember("grp-a-readers", Alice).Engine().Decide(Alice, OrgA, Crm, CrmRead);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, result.Reason);
    }

    [Fact]
    public void Removing_a_permission_from_the_role_revokes_it_and_restoring_it_grants_it_again()
    {
        var builder = Standard().RemoveRolePermission("role-a-reader", CrmRead);

        var removed = builder.Engine().Decide(Alice, OrgA, Crm, CrmRead);
        Assert.False(removed.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, removed.Reason);

        var restored = builder.RolePermission("role-a-reader", CrmRead).Engine().Decide(Alice, OrgA, Crm, CrmRead);
        Assert.True(restored.Allowed);
        Assert.Equal(["asg-a-readers"], restored.Via);
    }

    [Fact]
    public void Replacing_the_role_on_an_assignment_changes_exactly_what_it_grants()
    {
        var builder = Standard()
            .RemoveAssignment("asg-a-readers")
            .Assign("asg-a-readers", "grp-a-readers", "role-a-editor");

        var engine = builder.Engine();

        Assert.True(engine.Decide(Alice, OrgA, Crm, CrmUpdate).Allowed);
        Assert.True(engine.Decide(Alice, OrgA, Crm, CrmRead).Allowed);
    }

    [Fact]
    public void Deleting_the_group_revokes_everything_its_members_held_through_it()
    {
        var result = Standard().RemoveGroup("grp-a-readers").Engine().Decide(Alice, OrgA, Crm, CrmRead);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, result.Reason);
    }

    [Fact]
    public void Deleting_the_assignment_leaves_the_group_and_the_role_but_no_access()
    {
        var builder = Standard().RemoveAssignment("asg-a-readers");
        var tables = builder.Build();

        Assert.Contains(tables.Groups, group => group.GroupId == "grp-a-readers");
        Assert.Contains(tables.Roles, role => role.RoleId == "role-a-reader");
        Assert.Equal(DecisionReasonCodes.NoGrant, builder.Engine().Decide(Alice, OrgA, Crm, CrmRead).Reason);
    }

    // ---- no scope is ever needed ------------------------------------------------------------------------------

    [Fact]
    public void A_Standard_RBAC_permission_needs_no_scope_row_and_no_target()
    {
        var result = Standard().Engine().Decide(Alice, OrgA, Crm, CrmRead);

        Assert.True(result.Allowed);
        Assert.Equal(DecisionReasonCodes.Allowed, result.Reason);
    }

    [Theory]
    [InlineData("Person", "emp-nobody")]
    [InlineData("Brand", "brand-nowhere")]
    [InlineData("Customer", "cust-1")]
    [InlineData(null, "anything")]
    public void An_irrelevant_target_supplied_for_an_unscoped_permission_is_ignored(string? targetType, string targetId)
    {
        // The contract: a permission with no scope requirement is decided without a target, and a
        // target sent anyway changes nothing — the proxy sends whatever its manifest says.
        var result = Standard().Engine().Decide(Alice, OrgA, Crm, CrmRead, targetType, targetId);

        Assert.True(result.Allowed);
        Assert.Equal(["asg-a-readers"], result.Via);
    }

    [Fact]
    public void Scope_rows_on_a_Standard_RBAC_assignment_neither_help_nor_hinder()
    {
        // An administrator somehow attached a reach to an assignment whose permissions have no
        // dimension. The permission is unscoped: it is decided as before.
        var result = Standard()
            .Department("dept-a-x", OrgA).Employee("emp-a-x", OrgA, "dept-a-x")
            .Scope("asg-a-readers", Nebi.Authorization.Features.Decide.ScopeKind.Person, "emp-a-x")
            .Engine().Decide(Alice, OrgA, Crm, CrmRead);

        Assert.True(result.Allowed);
    }
}
