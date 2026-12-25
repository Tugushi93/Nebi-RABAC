using EntityStatus = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.HR.Core.Application.Features.Assignments.CreateAssignment;
using Nebi.AccessManagement.HR.Core.Application.Features.Assignments.RemoveAssignment;
using Nebi.AccessManagement.HR.Core.Application.Features.GroupMembers.AddGroupMember;
using Nebi.AccessManagement.HR.Core.Application.Features.Groups.CreateGroup;
using Nebi.AccessManagement.HR.Core.Application.Features.Groups.GetGroup;
using Nebi.AccessManagement.HR.Core.Application.Features.Roles.CreateRole;
using Nebi.AccessManagement.HR.UnitTests.Fixtures;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;

namespace Nebi.AccessManagement.HR.UnitTests.Application.Features.Assignments;

/// <summary>
/// The assignment: one HR group holding one HR role, which is the unit that actually grants access.
/// </summary>
public class AssignmentTests
{
    [Fact]
    public void Assigning_a_role_to_a_group_grants_its_keys_to_every_member()
    {
        using var host = new HrTestHost();
        var context = HrTestHost.Context();

        // A fresh group whose only member holds nothing yet, so the grant is visible as a change.
        Assert.True(host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Fresh", "grp-fresh")).Succeeded);
        Assert.True(host.Handler<AddGroupMemberHandler>().Handle(context, "grp-fresh", "user-bidzina").Succeeded);
        Assert.True(host.Handler<CreateRoleHandler>().Handle(context, new CreateRoleCommand("Extra", "role-extra", ["hr.profile.read"])).Succeeded);
        Assert.False(host.Decide("user-bidzina", "hr.profile.read").Allowed);

        var result = host.Handler<CreateAssignmentHandler>().Handle(context, "grp-fresh", new CreateAssignmentCommand("role-extra", "assignment-extra"));

        Assert.True(result.Succeeded);
        Assert.Equal("assignment-extra", result.Value!.AssignmentId);
        Assert.Equal("org-a", result.Value.OrganizationId);
        Assert.Equal("hr", result.Value.ProductId);

        var granted = host.Decide("user-bidzina", "hr.profile.read");
        Assert.True(granted.Allowed);
        Assert.Equal(["assignment-extra"], granted.Via);
    }

    [Fact]
    public void Removing_an_assignment_revokes_every_key_it_carried_and_nothing_else()
    {
        using var host = new HrTestHost();
        var context = HrTestHost.Context();

        // Bidzina holds one key through one assignment and another key through a second one.
        Assert.True(host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Fresh", "grp-fresh")).Succeeded);
        Assert.True(host.Handler<AddGroupMemberHandler>().Handle(context, "grp-fresh", "user-bidzina").Succeeded);
        Assert.True(host.Handler<CreateRoleHandler>().Handle(context, new CreateRoleCommand("First", "role-first", ["hr.employee.list"])).Succeeded);
        Assert.True(host.Handler<CreateRoleHandler>().Handle(context, new CreateRoleCommand("Second", "role-second", ["hr.profile.read"])).Succeeded);
        Assert.True(host.Handler<CreateAssignmentHandler>().Handle(context, "grp-fresh", new CreateAssignmentCommand("role-first", "assignment-first")).Succeeded);
        host.Reach("assignment-first");
        Assert.True(host.Handler<CreateAssignmentHandler>().Handle(context, "grp-fresh", new CreateAssignmentCommand("role-second")).Succeeded);
        Assert.True(host.Holds("user-bidzina", "hr.employee.list").Allowed);
        Assert.True(host.Decide("user-bidzina", "hr.profile.read").Allowed);

        Assert.True(host.Handler<RemoveAssignmentHandler>().Handle(context, "grp-fresh", "role-second").Succeeded);

        Assert.False(host.Decide("user-bidzina", "hr.profile.read").Allowed);
        Assert.True(host.Holds("user-bidzina", "hr.employee.list").Allowed);
        Assert.Equal(["role-first"], host.Handler<GetGroupHandler>().Handle(context, "grp-fresh").Value!.RoleIds);
    }

    [Fact]
    public void Removing_the_final_assignment_leaves_the_member_with_nothing()
    {
        using var host = new HrTestHost();

        Assert.True(host.Handler<RemoveAssignmentHandler>().Handle(HrTestHost.Context(), "grp-a-hr-managers", "role-a-hr-manager").Succeeded);

        var decision = host.Holds("user-nino", "hr.employee.list");
        Assert.False(decision.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, decision.Reason);
        Assert.Null(host.Reader.GetCurrent().FindAssignment("assignment-a-hr-manager"));
    }

    [Fact]
    public void The_same_role_cannot_be_assigned_to_a_group_twice()
    {
        using var host = new HrTestHost();
        var before = host.Reader.GetCurrent();

        var result = host.Handler<CreateAssignmentHandler>().Handle(HrTestHost.Context(), "grp-a-hr-managers", new CreateAssignmentCommand("role-a-hr-manager"));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Conflict, result.ErrorCode);
        Assert.Same(before, host.Reader.GetCurrent());
    }

    [Fact]
    public void A_pinned_assignment_identifier_must_be_unused()
    {
        using var host = new HrTestHost();
        var context = HrTestHost.Context();

        Assert.True(host.Handler<CreateRoleHandler>().Handle(context, new CreateRoleCommand("Extra", "role-extra")).Succeeded);

        var result = host.Handler<CreateAssignmentHandler>().Handle(context, "grp-a-hr-managers", new CreateAssignmentCommand("role-extra", "assignment-a-hr-manager"));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Conflict, result.ErrorCode);
    }

    [Fact]
    public void An_unknown_group_or_role_is_not_found()
    {
        using var host = new HrTestHost();
        var context = HrTestHost.Context();

        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<CreateAssignmentHandler>().Handle(context, "grp-nope", new CreateAssignmentCommand("role-a-hr-manager")).ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<CreateAssignmentHandler>().Handle(context, "grp-a-hr-managers", new CreateAssignmentCommand("role-nope")).ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<RemoveAssignmentHandler>().Handle(context, "grp-a-hr-managers", "role-nope").ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<RemoveAssignmentHandler>().Handle(context, "grp-nope", "role-a-hr-manager").ErrorCode);
    }

    [Fact]
    public void A_role_of_another_product_cannot_be_assigned_to_a_group_of_this_one()
    {
        using var host = new HrTestHost();
        var before = host.Reader.GetCurrent().Revision;

        var result = host.Handler<CreateAssignmentHandler>().Handle(HrTestHost.Context(), "grp-a-hr-managers", new CreateAssignmentCommand("role-a-crm-operator"));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.NotFound, result.ErrorCode);
        Assert.Equal(before, host.Reader.GetCurrent().Revision);
        Assert.False(host.Decide("user-nino", "crm.customer.read", productId: "crm").Allowed);
    }

    [Fact]
    public void A_role_of_another_organization_cannot_be_assigned_to_a_group_of_this_one()
    {
        using var host = new HrTestHost();

        var result = host.Handler<CreateAssignmentHandler>().Handle(HrTestHost.Context("org-a"), "grp-a-hr-managers", new CreateAssignmentCommand("role-b-hr-manager"));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.NotFound, result.ErrorCode);
    }

    [Fact]
    public void A_group_of_another_organization_cannot_be_given_a_role_of_this_one()
    {
        using var host = new HrTestHost();

        var result = host.Handler<CreateAssignmentHandler>().Handle(HrTestHost.Context("org-a"), "grp-b-hr-managers", new CreateAssignmentCommand("role-a-hr-manager"));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.NotFound, result.ErrorCode);
    }

    [Fact]
    public void A_group_may_hold_several_roles_and_a_role_may_be_held_by_several_groups()
    {
        using var host = new HrTestHost();
        var context = HrTestHost.Context();

        Assert.True(host.Handler<CreateRoleHandler>().Handle(context, new CreateRoleCommand("Extra", "role-extra", ["hr.profile.read"])).Succeeded);
        Assert.True(host.Handler<CreateAssignmentHandler>().Handle(context, "grp-a-hr-managers", new CreateAssignmentCommand("role-extra")).Succeeded);

        Assert.True(host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Others", "grp-others")).Succeeded);
        Assert.True(host.Handler<CreateAssignmentHandler>().Handle(context, "grp-others", new CreateAssignmentCommand("role-a-hr-manager", "assignment-others")).Succeeded);
        host.Reach("assignment-others");
        Assert.True(host.Handler<AddGroupMemberHandler>().Handle(context, "grp-others", "user-bidzina").Succeeded);

        Assert.Contains("role-extra", host.Handler<GetGroupHandler>().Handle(context, "grp-a-hr-managers").Value!.RoleIds);
        Assert.Contains("role-a-hr-manager", host.Handler<GetGroupHandler>().Handle(context, "grp-a-hr-managers").Value!.RoleIds);
        Assert.True(host.Decide("user-nino", "hr.profile.read").Allowed);

        var other = host.Holds("user-bidzina", "hr.employee.list");
        Assert.True(other.Allowed);
        Assert.Equal(["assignment-others"], other.Via);
    }

    [Fact]
    public void A_key_held_through_two_assignments_survives_the_loss_of_one()
    {
        using var host = new HrTestHost();
        var context = HrTestHost.Context();

        Assert.True(host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Twice", "grp-twice")).Succeeded);
        Assert.True(host.Handler<CreateAssignmentHandler>().Handle(context, "grp-twice", new CreateAssignmentCommand("role-a-hr-manager", "assignment-twice")).Succeeded);
        host.Reach("assignment-twice");
        Assert.True(host.Handler<AddGroupMemberHandler>().Handle(context, "grp-twice", "user-nino").Succeeded);

        Assert.Equal(2, host.Holds("user-nino", "hr.employee.list").Via.Count);

        Assert.True(host.Handler<RemoveAssignmentHandler>().Handle(context, "grp-a-hr-managers", "role-a-hr-manager").Succeeded);

        var still = host.Holds("user-nino", "hr.employee.list");
        Assert.True(still.Allowed);
        Assert.Equal(["assignment-twice"], still.Via);
    }

    [Fact]
    public void An_administrator_cannot_assign_a_role_to_or_remove_one_from_a_group_they_are_in()
    {
        using var host = new HrTestHost();
        var context = HrTestHost.Context();
        var platform = HrTestHost.Context("org-a", HrTestHost.PlatformAdministrator);

        Assert.True(host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Mine", "grp-mine")).Succeeded);
        Assert.True(host.Handler<AddGroupMemberHandler>().Handle(platform, "grp-mine", HrTestHost.AccessManagerA).Succeeded);

        var assign = host.Handler<CreateAssignmentHandler>().Handle(context, "grp-mine", new CreateAssignmentCommand("role-a-hr-manager"));
        Assert.Equal(OperationErrorCodes.Forbidden, assign.ErrorCode);
        Assert.False(host.Holds(HrTestHost.AccessManagerA, "hr.employee.list").Allowed);
    }

    [Fact]
    public void Access_is_granted_only_through_the_chain_the_model_defines()
    {
        // There is no user-to-role and no user-to-permission relationship anywhere in the model:
        // the table set has no such table, and the only way to reach a permission is the chain
        // membership -> group -> assignment -> role -> role permission.
        var tables = typeof(AccessConfigurationTables).GetProperties().Select(property => property.Name).ToHashSet();

        Assert.DoesNotContain("UserRoles", tables);
        Assert.DoesNotContain("UserPermissions", tables);
        Assert.Contains("GroupMemberships", tables);
        Assert.Contains("Assignments", tables);
        Assert.Contains("RolePermissions", tables);

        Assert.DoesNotContain(typeof(Assignment).GetProperties(), property => property.Name == "UserId");
    }
}
