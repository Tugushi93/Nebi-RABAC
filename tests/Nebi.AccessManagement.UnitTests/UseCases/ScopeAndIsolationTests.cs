using Nebi.Authorization.Common.Errors;
using Nebi.AccessManagement.Core.Application.Features.Groups.AddGroupMember;
using Nebi.AccessManagement.Core.Application.Features.Permissions.AttachPermissionToRole;
using Nebi.AccessManagement.Core.Application.Features.Scopes.ConfigureGrantScope;
using Nebi.AccessManagement.Core.Application.Features.Scopes.GetGrantScope;
using Nebi.AccessManagement.Core.Application.Features.Scopes.RemoveGrantScope;
using Nebi.AccessManagement.Core.Application;
using Nebi.Authorization.Features.Decide;

namespace Nebi.AccessManagement.UnitTests.UseCases;

/// <summary>
/// Scope configuration, and the boundaries that configuration cannot cross.
/// </summary>
public class ScopeAndIsolationTests
{
    [Fact]
    public void Changing_the_scope_of_a_grant_changes_the_next_decision()
    {
        using var host = new AccessManagementTestHost();
        var context = AccessManagementTestHost.Context("hr", "org-a");

        // Nino reaches Finance. emp-a-it-1 is in IT.
        Assert.True(Decide(host, "user-nino", "hr.employee.update", "emp-a-finance-1").Allowed);
        Assert.Equal(
            DecisionReasonCodes.TargetOutsideScope,
            Decide(host, "user-nino", "hr.employee.update", "emp-a-it-1").Reason);

        var result = host.Handler<ConfigureGrantScopeHandler>().Handle(
            context,
            "grant-a-hr-manager",
            new ConfigureGrantScopeRequest([new ScopeRowRequest("DirectoryGroup", "dg-a-it")]));

        Assert.True(result.Succeeded);

        // Replacing rather than appending means the old reach is gone in the same commit.
        Assert.True(Decide(host, "user-nino", "hr.employee.update", "emp-a-it-1").Allowed);
        Assert.Equal(
            DecisionReasonCodes.TargetOutsideScope,
            Decide(host, "user-nino", "hr.employee.update", "emp-a-finance-1").Reason);
    }

    [Fact]
    public void Removing_the_scope_of_a_grant_narrows_it_to_nothing()
    {
        using var host = new AccessManagementTestHost();
        var context = AccessManagementTestHost.Context("hr", "org-a");

        Assert.True(host.Handler<RemoveGrantScopeHandler>().Handle(context, "grant-a-hr-manager").Succeeded);

        // A scope-bearing permission with no row reaches nothing. Non-scoped permissions of the
        // same role still work, because they never consulted scope.
        Assert.Equal(
            DecisionReasonCodes.NoScopeRow,
            Decide(host, "user-nino", "hr.employee.update", "emp-a-finance-1").Reason);

        Assert.True(Decide(host, "user-nino", "hr.employee.list", target: null).Allowed);
    }

    [Fact]
    public void Scope_can_be_read_back_as_it_was_configured()
    {
        using var host = new AccessManagementTestHost();
        var context = AccessManagementTestHost.Context("hr", "org-a");

        host.Handler<ConfigureGrantScopeHandler>().Handle(
            context,
            "grant-a-hr-manager",
            new ConfigureGrantScopeRequest(
            [
                new ScopeRowRequest("DirectoryGroup", "dg-a-finance"),
                new ScopeRowRequest("Person", "emp-a-it-1")
            ]));

        var read = host.Handler<GetGrantScopeHandler>().Handle(context, "grant-a-hr-manager");

        Assert.True(read.Succeeded);
        Assert.Equal(2, read.Value!.Scopes.Count);
        Assert.Contains(read.Value.Scopes, scope => scope.Kind == "DirectoryGroup" && scope.Value == "dg-a-finance");
        Assert.Contains(read.Value.Scopes, scope => scope.Kind == "Person" && scope.Value == "emp-a-it-1");
    }

    [Fact]
    public void A_scope_row_pointing_into_another_organization_is_refused()
    {
        using var host = new AccessManagementTestHost();
        var context = AccessManagementTestHost.Context("hr", "org-a");
        var before = host.Reader.GetCurrent().Revision;

        var result = host.Handler<ConfigureGrantScopeHandler>().Handle(
            context,
            "grant-a-hr-manager",
            new ConfigureGrantScopeRequest([new ScopeRowRequest("DirectoryGroup", "dg-b-finance")]));

        Assert.False(result.Succeeded);
        Assert.Equal(before, host.Reader.GetCurrent().Revision);
        Assert.True(Decide(host, "user-nino", "hr.employee.update", "emp-a-finance-1").Allowed);
    }

    [Fact]
    public void Scope_cannot_be_configured_for_a_StandardRbac_product()
    {
        using var host = new AccessManagementTestHost();

        var result = host.Handler<ConfigureGrantScopeHandler>().Handle(
            AccessManagementTestHost.Context("crm", "org-a"),
            "grant-a-crm-admin",
            new ConfigureGrantScopeRequest([new ScopeRowRequest("EveryoneInOrganization")]));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.ValidationFailed, result.ErrorCode);
    }

    [Fact]
    public void An_unsupported_scope_kind_is_refused()
    {
        using var host = new AccessManagementTestHost();

        var result = host.Handler<ConfigureGrantScopeHandler>().Handle(
            AccessManagementTestHost.Context("hr", "org-a"),
            "grant-a-hr-manager",
            new ConfigureGrantScopeRequest([new ScopeRowRequest("ManagerChain", "two_levels_up")]));

        Assert.False(result.Succeeded);
        Assert.Contains("not supported", result.Message);
    }

    [Fact]
    public void HolderGroup_is_accepted_for_HR()
    {
        // Reach that follows the holder: no identifier is written down, so nothing has to be
        // edited when somebody moves between units.
        using var host = new AccessManagementTestHost();

        var result = host.Handler<ConfigureGrantScopeHandler>().Handle(
            AccessManagementTestHost.Context("hr", "org-a"),
            "grant-a-hr-manager",
            new ConfigureGrantScopeRequest([new ScopeRowRequest("HolderGroup", "my_units")]));

        Assert.True(result.Succeeded, result.Message);

        var row = Assert.Single(result.Value!.Scopes);
        Assert.Equal("HolderGroup", row.Kind);
        Assert.Equal("my_units", row.Value);
    }

    [Fact]
    public void A_HolderGroup_selector_the_engine_does_not_implement_is_refused()
    {
        // Storing it would produce a row that silently reaches nobody, which looks like a
        // misconfigured scope rather than an unsupported one.
        using var host = new AccessManagementTestHost();

        var result = host.Handler<ConfigureGrantScopeHandler>().Handle(
            AccessManagementTestHost.Context("hr", "org-a"),
            "grant-a-hr-manager",
            new ConfigureGrantScopeRequest([new ScopeRowRequest("HolderGroup", "my_whole_company")]));

        Assert.False(result.Succeeded);
        Assert.Contains("my_whole_company", result.Message);
    }

    [Fact]
    public void A_directory_group_of_another_organization_cannot_be_named()
    {
        using var host = new AccessManagementTestHost();

        var result = host.Handler<ConfigureGrantScopeHandler>().Handle(
            AccessManagementTestHost.Context("hr", "org-a"),
            "grant-a-hr-manager",
            new ConfigureGrantScopeRequest([new ScopeRowRequest("DirectoryGroup", "dg-b-finance")]));

        Assert.False(result.Succeeded);
    }

    // ---- product isolation ---------------------------------------------------------------------

    [Fact]
    public void A_permission_of_another_product_cannot_be_attached_to_a_role()
    {
        using var host = new AccessManagementTestHost();
        var before = host.Reader.GetCurrent().Revision;

        var result = host.Handler<AttachPermissionToRoleHandler>().Handle(
            AccessManagementTestHost.Context("crm", "org-a"),
            "role-crm-operator",
            "hr.employee.read");

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.ValidationFailed, result.ErrorCode);
        Assert.Equal(before, host.Reader.GetCurrent().Revision);
    }

    [Fact]
    public void A_role_of_another_product_is_not_visible_or_assignable()
    {
        using var host = new AccessManagementTestHost();

        var result = host.Handler<Core.Application.Features.Assignments.AssignRoleToGroup.AssignRoleToGroupHandler>()
            .Handle(
                AccessManagementTestHost.Context("crm", "org-a"),
                "grp-a-crm-operators",
                new Core.Application.Features.Assignments.AssignRoleToGroup.AssignRoleToGroupRequest("role-hr-manager"));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.NotFound, result.ErrorCode);
    }

    [Fact]
    public void HR_access_does_not_carry_into_Chat()
    {
        using var host = new AccessManagementTestHost();

        // Nino is an HR Manager in org-a and is in no Chat group.
        Assert.True(Decide(host, "user-nino", "hr.employee.list", target: null).Allowed);

        var chat = host.Handler<IAuthorizationDecisionService>().Decide(new AuthorizationDecisionInput
        {
            UserId = "user-nino",
            OrganizationId = "org-a",
            ProductId = "chat",
            PermissionKey = "chat.message.read"
        });

        Assert.False(chat.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, chat.Reason);

        var hrAccess = host.Handler<Core.Application.Features.Users.GetUserAccess.GetUserAccessHandler>()
            .Handle(AccessManagementTestHost.Context("hr", "org-a"), "user-nino");

        Assert.All(hrAccess.Value!.PermissionKeys, key => Assert.StartsWith("hr.", key));
    }

    // ---- organization isolation ------------------------------------------------------------------

    [Fact]
    public void A_user_cannot_be_added_to_a_group_of_an_organization_they_do_not_belong_to()
    {
        using var host = new AccessManagementTestHost();
        var before = host.Reader.GetCurrent().Revision;

        var result = host.Handler<AddGroupMemberHandler>().Handle(
            AccessManagementTestHost.Context("hr", "org-a"),
            "grp-a-hr-viewers",
            "user-mariam");

        Assert.False(result.Succeeded);
        Assert.Contains("no active membership", result.Message);
        Assert.Equal(before, host.Reader.GetCurrent().Revision);
    }

    [Fact]
    public void A_permission_held_in_one_organization_is_not_held_in_another()
    {
        using var host = new AccessManagementTestHost();

        Assert.True(Decide(host, "user-giorgi", "hr.employee.list", target: null).Allowed);

        var inOrgB = host.Handler<IAuthorizationDecisionService>().Decide(new AuthorizationDecisionInput
        {
            UserId = "user-giorgi",
            OrganizationId = "org-b",
            ProductId = "hr",
            PermissionKey = "hr.employee.list"
        });

        Assert.False(inOrgB.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, inOrgB.Reason);
    }

    private static AuthorizationDecisionResult Decide(
        AccessManagementTestHost host,
        string userId,
        string permissionKey,
        string? target)
        => host.Handler<IAuthorizationDecisionService>().Decide(new AuthorizationDecisionInput
        {
            UserId = userId,
            OrganizationId = "org-a",
            ProductId = "hr",
            PermissionKey = permissionKey,
            TargetType = target is null ? null : "Person",
            TargetId = target
        });
}
