using EntityStatus = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.HR.Core.Application.Features.Assignments.CreateAssignment;
using Nebi.AccessManagement.HR.Core.Application.Features.Groups.CreateGroup;
using Nebi.AccessManagement.HR.Core.Application.Features.Groups.DeleteGroup;
using Nebi.AccessManagement.HR.Core.Application.Features.Groups.GetGroup;
using Nebi.AccessManagement.HR.Core.Application.Features.Groups.GetGroups;
using Nebi.AccessManagement.HR.Core.Application.Features.Groups.UpdateGroup;
using Nebi.AccessManagement.HR.Core.Application.Features.Roles.CreateRole;
using Nebi.AccessManagement.HR.UnitTests.Fixtures;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;

namespace Nebi.AccessManagement.HR.UnitTests.Application.Features.Groups;

/// <summary>Creating, renaming, reading, listing and deleting HR groups.</summary>
public class GroupTests
{
    [Fact]
    public void A_group_is_created_in_the_context_it_was_asked_for()
    {
        using var host = new HrTestHost();

        var result = host.Handler<CreateGroupHandler>()
            .Handle(HrTestHost.Context(), new CreateGroupCommand("Night Shift", "grp-night"));

        Assert.True(result.Succeeded);
        Assert.Equal("grp-night", result.Value!.GroupId);
        Assert.Equal("hr", result.Value.ProductId);
        Assert.Equal("org-a", result.Value.OrganizationId);
        Assert.Empty(result.Value.MemberUserIds);
        Assert.Empty(result.Value.RoleIds);

        var stored = host.Reader.GetCurrent().FindGroup("grp-night");
        Assert.NotNull(stored);
        Assert.Equal("hr", stored!.ProductId);
    }

    [Fact]
    public void A_group_identifier_is_generated_when_none_is_given()
    {
        using var host = new HrTestHost();

        var result = host.Handler<CreateGroupHandler>().Handle(HrTestHost.Context(), new CreateGroupCommand("Generated"));

        Assert.True(result.Succeeded);
        Assert.StartsWith("grp-", result.Value!.GroupId);
        Assert.NotNull(host.Reader.GetCurrent().FindGroup(result.Value.GroupId));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_group_needs_a_name(string name)
    {
        using var host = new HrTestHost();
        var before = host.Reader.GetCurrent().Revision;

        var result = host.Handler<CreateGroupHandler>().Handle(HrTestHost.Context(), new CreateGroupCommand(name, "grp-nameless"));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.ValidationFailed, result.ErrorCode);
        Assert.Equal(before, host.Reader.GetCurrent().Revision);
        Assert.Null(host.Reader.GetCurrent().FindGroup("grp-nameless"));
    }

    [Fact]
    public void A_duplicate_group_identifier_is_refused_and_changes_nothing()
    {
        using var host = new HrTestHost();
        var before = host.Reader.GetCurrent();

        var result = host.Handler<CreateGroupHandler>()
            .Handle(HrTestHost.Context(), new CreateGroupCommand("Another name", "grp-a-hr-managers"));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Conflict, result.ErrorCode);
        Assert.Same(before, host.Reader.GetCurrent());
        Assert.Equal("HR Managers (A)", host.Reader.GetCurrent().FindGroup("grp-a-hr-managers")!.Name);
    }

    [Theory]
    [InlineData("HR Managers (A)")]
    [InlineData("HR MANAGERS (A)")]
    [InlineData("  HR Managers (A)  ")]
    public void A_group_name_is_unique_within_the_organization_and_product_regardless_of_case(string name)
    {
        // Two groups an administrator cannot tell apart in a list are how somebody ends up in the
        // wrong one.
        using var host = new HrTestHost();

        var result = host.Handler<CreateGroupHandler>().Handle(HrTestHost.Context(), new CreateGroupCommand(name, "grp-lookalike"));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Conflict, result.ErrorCode);
    }

    [Fact]
    public void The_same_group_name_may_exist_in_another_organization()
    {
        // The same name in another organization is a different group and none of this one's
        // business.
        using var host = new HrTestHost();

        var inOrgB = host.Handler<CreateGroupHandler>()
            .Handle(HrTestHost.Context("org-b", HrTestHost.AccessManagerB), new CreateGroupCommand("HR Managers (A)", "grp-b-lookalike"));

        Assert.True(inOrgB.Succeeded);
    }

    [Fact]
    public void A_group_is_renamed_without_changing_who_is_in_it_or_what_it_holds()
    {
        using var host = new HrTestHost();

        var result = host.Handler<UpdateGroupHandler>()
            .Handle(HrTestHost.Context(), "grp-a-hr-managers", new UpdateGroupCommand("Renamed"));

        Assert.True(result.Succeeded);
        Assert.Equal("Renamed", result.Value!.Name);
        Assert.Contains("user-nino", result.Value.MemberUserIds);
        Assert.Contains("role-a-hr-manager", result.Value.RoleIds);
        Assert.True(host.Holds("user-nino", "hr.employee.list").Allowed);
    }

    [Fact]
    public void Renaming_to_the_name_the_group_already_has_is_not_a_collision()
    {
        using var host = new HrTestHost();

        var result = host.Handler<UpdateGroupHandler>()
            .Handle(HrTestHost.Context(), "grp-a-hr-managers", new UpdateGroupCommand("hr managers (a)"));

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Renaming_to_another_group_name_is_refused()
    {
        using var host = new HrTestHost();

        Assert.True(host.Handler<CreateGroupHandler>()
            .Handle(HrTestHost.Context(), new CreateGroupCommand("Taken", "grp-taken")).Succeeded);

        var result = host.Handler<UpdateGroupHandler>()
            .Handle(HrTestHost.Context(), "grp-a-hr-managers", new UpdateGroupCommand("taken"));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Conflict, result.ErrorCode);
    }

    [Fact]
    public void Renaming_needs_a_name()
    {
        using var host = new HrTestHost();

        var result = host.Handler<UpdateGroupHandler>().Handle(HrTestHost.Context(), "grp-a-hr-managers", new UpdateGroupCommand(" "));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.ValidationFailed, result.ErrorCode);
    }

    [Fact]
    public void An_unknown_group_is_not_found_for_read_rename_and_delete()
    {
        using var host = new HrTestHost();
        var context = HrTestHost.Context();

        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<GetGroupHandler>().Handle(context, "grp-nope").ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<UpdateGroupHandler>().Handle(context, "grp-nope", new UpdateGroupCommand("x")).ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<DeleteGroupHandler>().Handle(context, "grp-nope").ErrorCode);
    }

    [Fact]
    public void A_group_of_another_product_does_not_exist_in_this_context()
    {
        // Reported as absent rather than as forbidden: saying "forbidden" would confirm that
        // another product's group is there.
        using var host = new HrTestHost();
        var context = HrTestHost.Context();

        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<GetGroupHandler>().Handle(context, "grp-a-crm-operators").ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<UpdateGroupHandler>().Handle(context, "grp-a-crm-operators", new UpdateGroupCommand("Stolen")).ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<DeleteGroupHandler>().Handle(context, "grp-a-crm-operators").ErrorCode);

        Assert.NotNull(host.Reader.GetCurrent().FindGroup("grp-a-crm-operators"));
        Assert.DoesNotContain(host.Handler<GetGroupsHandler>().Handle(context).Value!, group => group.GroupId == "grp-a-crm-operators");
    }

    [Fact]
    public void A_group_of_another_organization_does_not_exist_in_this_context()
    {
        using var host = new HrTestHost();
        var context = HrTestHost.Context("org-a");

        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<GetGroupHandler>().Handle(context, "grp-b-hr-managers").ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<DeleteGroupHandler>().Handle(context, "grp-b-hr-managers").ErrorCode);
        Assert.NotNull(host.Reader.GetCurrent().FindGroup("grp-b-hr-managers"));
    }

    [Fact]
    public void Listing_returns_only_this_product_and_organization()
    {
        using var host = new HrTestHost();

        var groups = host.Handler<GetGroupsHandler>().Handle(HrTestHost.Context()).Value!;

        Assert.NotEmpty(groups);
        Assert.All(groups, group => Assert.Equal("hr", group.ProductId));
        Assert.All(groups, group => Assert.Equal("org-a", group.OrganizationId));
        Assert.Contains(groups, group => group.GroupId == "grp-a-hr-managers" && group.MemberUserIds.Contains("user-nino") && group.RoleIds.Contains("role-a-hr-manager"));
    }

    [Fact]
    public void Reading_a_group_shows_its_members_and_roles()
    {
        using var host = new HrTestHost();

        var group = host.Handler<GetGroupHandler>().Handle(HrTestHost.Context(), "grp-a-hr-managers").Value!;

        Assert.Equal("HR Managers (A)", group.Name);
        Assert.Contains("user-nino", group.MemberUserIds);
        Assert.Contains("role-a-hr-manager", group.RoleIds);
    }

    [Fact]
    public void Deleting_a_group_removes_its_assignments_and_revokes_what_they_granted()
    {
        using var host = new HrTestHost();

        Assert.True(host.Holds("user-nino", "hr.employee.list").Allowed);

        Assert.True(host.Handler<DeleteGroupHandler>().Handle(HrTestHost.Context(), "grp-a-hr-managers").Succeeded);

        var view = host.Reader.GetCurrent();
        Assert.Null(view.FindGroup("grp-a-hr-managers"));
        Assert.Null(view.FindAssignment("assignment-a-hr-manager"));
        Assert.Empty(view.GetGroupMembers("grp-a-hr-managers"));

        var revoked = host.Holds("user-nino", "hr.employee.list");
        Assert.False(revoked.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, revoked.Reason);

        // The role survives the group. Deleting a group takes away a grant, not a role.
        Assert.NotNull(view.FindRole("role-a-hr-manager"));
    }

    [Fact]
    public void Deleting_a_group_the_administrator_is_in_is_refused()
    {
        // Changing a group you are in is changing your own access.
        using var host = new HrTestHost();
        var context = HrTestHost.Context();

        Assert.True(host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Mine", "grp-mine")).Succeeded);

        // Keti cannot add herself, so the membership is seeded through another administrator.
        var platform = HrTestHost.Context("org-a", HrTestHost.PlatformAdministrator);
        Assert.True(host.Handler<Nebi.AccessManagement.HR.Core.Application.Features.GroupMembers.AddGroupMember.AddGroupMemberHandler>()
            .Handle(platform, "grp-mine", HrTestHost.AccessManagerA).Succeeded);

        var result = host.Handler<DeleteGroupHandler>().Handle(context, "grp-mine");

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Forbidden, result.ErrorCode);
        Assert.NotNull(host.Reader.GetCurrent().FindGroup("grp-mine"));
    }

    [Fact]
    public void Every_group_change_is_audited_and_a_refused_one_is_not()
    {
        using var host = new HrTestHost();
        var context = HrTestHost.Context();

        host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Audited", "grp-audited"));
        host.Handler<UpdateGroupHandler>().Handle(context, "grp-audited", new UpdateGroupCommand("Audited twice"));
        host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Refused", "grp-audited"));
        host.Handler<DeleteGroupHandler>().Handle(context, "grp-audited");

        var records = host.Reader.GetCurrent().AuditRecords.Where(record => record.EntityId == "grp-audited").ToArray();

        Assert.Equal(["group.created", "group.updated", "group.deleted"], records.Select(record => record.Action));
        Assert.All(records, record => Assert.Equal(HrTestHost.AccessManagerA, record.ActorId));
        Assert.All(records, record => Assert.Equal("hr", record.ProductId));
        Assert.Equal("Audited", records[1].PreviousValue);
        Assert.Equal("Audited twice", records[1].NewValue);
    }
}
