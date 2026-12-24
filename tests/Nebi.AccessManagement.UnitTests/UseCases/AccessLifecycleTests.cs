using Nebi.Authorization.Common.Errors;
using Nebi.AccessManagement.Core.Application.Features.Assignments.CreateAssignment;
using Nebi.AccessManagement.Core.Application.Features.Assignments.RemoveAssignment;
using Nebi.AccessManagement.Core.Application.Features.Audit.GetAuditHistory;
using Nebi.AccessManagement.Core.Application.Features.Groups.AddGroupMember;
using Nebi.AccessManagement.Core.Application.Features.Groups.CreateGroup;
using Nebi.AccessManagement.Core.Application.Features.Groups.DeleteGroup;
using Nebi.AccessManagement.Core.Application.Features.Groups.GetGroup;
using Nebi.AccessManagement.Core.Application.Features.Groups.RemoveGroupMember;
using Nebi.AccessManagement.Core.Application.Features.Permissions.AttachPermissionToRole;
using Nebi.AccessManagement.Core.Application.Features.Permissions.RemovePermissionFromRole;
using Nebi.AccessManagement.Core.Application.Features.Roles.CreateRole;
using Nebi.AccessManagement.Core.Application.Features.Roles.DeleteRole;
using Nebi.AccessManagement.Core.Application.Features.Users.GetUserAccess;
using Nebi.AccessManagement.Core.Application.Features.Users.ListProductUsers;
using Nebi.AccessManagement.Core.Application;
using Nebi.Authorization.Features.Decide;

namespace Nebi.AccessManagement.UnitTests.UseCases;

/// <summary>
/// Configuring access and then seeing the engine act on it.
/// </summary>
/// <remarks>
/// These run both modules over one store, so every assertion about a decision is an assertion
/// about what the configuration change actually did, not about what the test asked for.
/// </remarks>
public class AccessLifecycleTests
{
    [Fact]
    public void A_new_group_role_and_member_grant_a_permission_that_was_not_held()
    {
        using var host = new AccessManagementTestHost();
        var context = AccessManagementTestHost.Context("crm", "org-a");

        // Levan is in org-a and has no CRM access at all.
        Assert.False(Decide(host, "user-levan", "org-a", "crm", "crm.customer.read").Allowed);

        Assert.True(host.Handler<CreateGroupHandler>()
            .Handle(context, new CreateGroupRequest("CRM Readers", "grp-a-crm-readers")).Succeeded);

        Assert.True(host.Handler<CreateRoleHandler>()
            .Handle(context, new CreateRoleRequest("CRM Reader", "role-crm-reader")).Succeeded);

        Assert.True(host.Handler<AttachPermissionToRoleHandler>()
            .Handle(context, "role-crm-reader", "crm.customer.read").Succeeded);

        Assert.True(host.Handler<CreateAssignmentHandler>()
            .Handle(context, "grp-a-crm-readers", new CreateAssignmentRequest("role-crm-reader", "assignment-a-crm-reader"))
            .Succeeded);

        Assert.True(host.Handler<AddGroupMemberHandler>()
            .Handle(context, "grp-a-crm-readers", "user-levan").Succeeded);

        var granted = Decide(host, "user-levan", "org-a", "crm", "crm.customer.read");

        Assert.True(granted.Allowed);
        Assert.Equal(["assignment-a-crm-reader"], granted.Via);
    }

    [Fact]
    public void Removing_a_group_membership_revokes_the_permission()
    {
        using var host = new AccessManagementTestHost();
        var context = AccessManagementTestHost.Context("crm", "org-a");

        Assert.True(Decide(host, "user-nino", "org-a", "crm", "crm.customer.list").Allowed);

        Assert.True(host.Handler<RemoveGroupMemberHandler>()
            .Handle(context, "grp-a-crm-operators", "user-nino").Succeeded);

        var revoked = Decide(host, "user-nino", "org-a", "crm", "crm.customer.list");

        Assert.False(revoked.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, revoked.Reason);
    }

    [Fact]
    public void Removing_an_assignment_revokes_every_permission_it_carried()
    {
        using var host = new AccessManagementTestHost();
        var context = AccessManagementTestHost.Context("crm", "org-a");

        Assert.True(Decide(host, "user-dato", "org-a", "crm", "crm.customer.create").Allowed);

        Assert.True(host.Handler<RemoveAssignmentHandler>()
            .Handle(context, "grp-a-crm-admins", "role-a-crm-administrator").Succeeded);

        Assert.False(Decide(host, "user-dato", "org-a", "crm", "crm.customer.create").Allowed);

        // Dato is also a CRM Operator, so what that role carries still works. Revocation removed
        // one assignment, not the user.
        Assert.True(Decide(host, "user-dato", "org-a", "crm", "crm.customer.list").Allowed);
    }

    [Fact]
    public void Removing_a_permission_from_a_role_revokes_it_only_where_no_other_role_carries_it()
    {
        using var host = new AccessManagementTestHost();
        var context = AccessManagementTestHost.Context("crm", "org-a");

        Assert.True(host.Handler<RemovePermissionFromRoleHandler>()
            .Handle(context, "role-a-crm-operator", "crm.customer.list").Succeeded);

        // Nino holds the operator role and nothing else in CRM, so she loses the key.
        Assert.False(Decide(host, "user-nino", "org-a", "crm", "crm.customer.list").Allowed);

        // Dato is also a CRM Administrator, and that role carries the same key. Access is the
        // union of a user's assignments, so removing it from one role does not revoke it for someone
        // who has it through another. Revoking it for Dato means removing it from both.
        Assert.True(Decide(host, "user-dato", "org-a", "crm", "crm.customer.list").Allowed);

        Assert.True(host.Handler<RemovePermissionFromRoleHandler>()
            .Handle(context, "role-a-crm-administrator", "crm.customer.list").Succeeded);

        Assert.False(Decide(host, "user-dato", "org-a", "crm", "crm.customer.list").Allowed);
    }

    [Fact]
    public void Deleting_a_group_revokes_access_and_removes_its_grants()
    {
        using var host = new AccessManagementTestHost();
        var context = AccessManagementTestHost.Context("crm", "org-a");

        Assert.True(host.Handler<DeleteGroupHandler>().Handle(context, "grp-a-crm-admins").Succeeded);

        Assert.False(Decide(host, "user-dato", "org-a", "crm", "crm.customer.update").Allowed);
        Assert.False(host.Handler<GetGroupHandler>().Handle(context, "grp-a-crm-admins").Succeeded);
        Assert.Null(host.Reader.GetCurrent().FindAssignment("assignment-a-crm-admin"));
    }

    [Fact]
    public void A_role_that_a_group_still_holds_cannot_be_deleted()
    {
        // Cascading would revoke access for every holder in one request, with nothing to show
        // how much it took away.
        using var host = new AccessManagementTestHost();
        var context = AccessManagementTestHost.Context("crm", "org-a");

        var result = host.Handler<DeleteRoleHandler>().Handle(context, "role-a-crm-administrator");

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Conflict, result.ErrorCode);
        Assert.True(Decide(host, "user-dato", "org-a", "crm", "crm.customer.update").Allowed);
    }

    [Fact]
    public void A_custom_role_can_be_deleted_once_nothing_holds_it()
    {
        // A role belongs to exactly one organization, so "nothing holds it" is a question about
        // this organization's groups and no other. A Default role cannot be deleted at all; this
        // is the Custom role of org-a.
        using var host = new AccessManagementTestHost();
        var context = AccessManagementTestHost.Context("crm", "org-a");

        Assert.True(host.Handler<CreateAssignmentHandler>()
            .Handle(context, "grp-a-crm-admins", new CreateAssignmentRequest("role-a-crm-sales-manager"))
            .Succeeded);

        // Held, so refused.
        Assert.False(host.Handler<DeleteRoleHandler>().Handle(context, "role-a-crm-sales-manager").Succeeded);

        Assert.True(host.Handler<RemoveAssignmentHandler>()
            .Handle(context, "grp-a-crm-admins", "role-a-crm-sales-manager").Succeeded);

        Assert.True(host.Handler<DeleteRoleHandler>().Handle(context, "role-a-crm-sales-manager").Succeeded);
    }

    [Fact]
    public void User_access_shows_the_grants_a_permission_came_through()
    {
        using var host = new AccessManagementTestHost();

        var result = host.Handler<GetUserAccessHandler>()
            .Handle(AccessManagementTestHost.Context("hr", "org-a"), "user-nino");

        Assert.True(result.Succeeded);

        // Nino is an active member of an active organization, in an enabled product, holding a
        // scope-bearing key through an assignment that has a reach. Configured and effective
        // therefore agree.
        Assert.Contains("hr.employee.update", result.Value!.ConfiguredPermissions);
        Assert.Contains("hr.employee.update", result.Value.EffectivePermissions);
        Assert.Empty(result.Value.IneffectivePermissions);
        Assert.Equal("allowed", result.Value.Reason);

        Assert.Contains(result.Value.Assignments, assignment => assignment.AssignmentId == "assignment-a-hr-manager");
        Assert.Contains(
            result.Value.Assignments,
            assignment => assignment.Scopes.Any(scope =>
                scope.Kind == "DirectoryGroup" && scope.Value == "dg-a-finance"));
    }

    [Fact]
    public void Product_users_are_those_with_a_group_in_this_product_and_organization()
    {
        using var host = new AccessManagementTestHost();

        var hr = host.Handler<ListProductUsersHandler>().Handle(AccessManagementTestHost.Context("hr", "org-a"));
        var crm = host.Handler<ListProductUsersHandler>().Handle(AccessManagementTestHost.Context("crm", "org-a"));

        Assert.Contains(hr.Value!, user => user.UserId == "user-nino");
        Assert.DoesNotContain(hr.Value!, user => user.UserId == "user-dato");
        Assert.Contains(crm.Value!, user => user.UserId == "user-dato");
    }

    [Fact]
    public void Every_successful_change_is_in_the_audit_history()
    {
        using var host = new AccessManagementTestHost();
        var context = AccessManagementTestHost.Context("crm", "org-a");

        host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupRequest("Audited", "grp-audited"));
        host.Handler<RemoveGroupMemberHandler>().Handle(context, "grp-a-crm-operators", "user-nino");

        var audit = host.Handler<GetAuditHistoryHandler>().Handle(context);

        Assert.True(audit.Succeeded);
        Assert.Contains(audit.Value!, record => record.Action == "group.created" && record.EntityId == "grp-audited");
        Assert.Contains(audit.Value!, record =>
            record.Action == "group.member.removed" && record.PreviousValue == "user-nino");

        Assert.All(audit.Value!, record =>
        {
            Assert.Equal(AccessManagementTestHost.AccessManagerA, record.ActorId);
            Assert.Equal("test-correlation", record.CorrelationId);
            Assert.NotEqual(default, record.TimestampUtc);
        });
    }

    [Fact]
    public void A_refused_change_leaves_no_audit_record_and_no_effect()
    {
        using var host = new AccessManagementTestHost();
        var context = AccessManagementTestHost.Context("crm", "org-a");

        var before = host.Reader.GetCurrent().Revision;

        // Mariam belongs to org-b only, so she cannot be placed in an org-a group.
        var result = host.Handler<AddGroupMemberHandler>().Handle(context, "grp-a-crm-operators", "user-mariam");

        Assert.False(result.Succeeded);
        Assert.Equal(before, host.Reader.GetCurrent().Revision);

        var audit = host.Handler<GetAuditHistoryHandler>().Handle(context);
        Assert.DoesNotContain(audit.Value!, record => record.NewValue == "user-mariam");
    }

    private static AuthorizationDecisionResult Decide(
        AccessManagementTestHost host,
        string userId,
        string organizationId,
        string productId,
        string permissionKey)
        => host.Handler<IAuthorizationDecisionService>().Decide(new AuthorizationDecisionInput
        {
            UserId = userId,
            OrganizationId = organizationId,
            ProductId = productId,
            PermissionKey = permissionKey
        });
}
