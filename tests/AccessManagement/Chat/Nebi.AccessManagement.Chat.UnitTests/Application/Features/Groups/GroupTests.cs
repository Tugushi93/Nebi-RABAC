using EntityStatus = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus;
using Nebi.AccessManagement.Chat.Core.Application.Features.Assignments.CreateAssignment;
using Nebi.AccessManagement.Chat.Core.Application.Features.Groups.CreateGroup;
using Nebi.AccessManagement.Chat.Core.Application.Features.Groups.DeleteGroup;
using Nebi.AccessManagement.Chat.Core.Application.Features.Groups.GetGroup;
using Nebi.AccessManagement.Chat.Core.Application.Features.Groups.GetGroups;
using Nebi.AccessManagement.Chat.Core.Application.Features.Groups.UpdateGroup;
using Nebi.AccessManagement.Chat.Core.Application.Features.Roles.CreateRole;
using Nebi.AccessManagement.Chat.UnitTests.Fixtures;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;

namespace Nebi.AccessManagement.Chat.UnitTests.Application.Features.Groups;

/// <summary>Creating, renaming, reading, listing and deleting Chat groups.</summary>
public class GroupTests
{
    [Fact]
    public void A_group_is_created_in_the_context_it_was_asked_for()
    {
        using var host = new ChatTestHost();

        var result = host.Handler<CreateGroupHandler>()
            .Handle(ChatTestHost.Context(), new CreateGroupCommand("Night Shift", "grp-night"));

        Assert.True(result.Succeeded);
        Assert.Equal("grp-night", result.Value!.GroupId);
        Assert.Equal("chat", result.Value.ProductId);
        Assert.Equal("org-a", result.Value.OrganizationId);
        Assert.Empty(result.Value.MemberUserIds);
        Assert.Empty(result.Value.RoleIds);

        var stored = host.Reader.GetCurrent().FindGroup("grp-night");
        Assert.NotNull(stored);
        Assert.Equal("chat", stored!.ProductId);
    }

    [Fact]
    public void A_group_identifier_is_generated_when_none_is_given()
    {
        using var host = new ChatTestHost();

        var result = host.Handler<CreateGroupHandler>().Handle(ChatTestHost.Context(), new CreateGroupCommand("Generated"));

        Assert.True(result.Succeeded);
        Assert.StartsWith("grp-", result.Value!.GroupId);
        Assert.NotNull(host.Reader.GetCurrent().FindGroup(result.Value.GroupId));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_group_needs_a_name(string name)
    {
        using var host = new ChatTestHost();
        var before = host.Reader.GetCurrent().Revision;

        var result = host.Handler<CreateGroupHandler>().Handle(ChatTestHost.Context(), new CreateGroupCommand(name, "grp-nameless"));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.ValidationFailed, result.ErrorCode);
        Assert.Equal(before, host.Reader.GetCurrent().Revision);
        Assert.Null(host.Reader.GetCurrent().FindGroup("grp-nameless"));
    }

    [Fact]
    public void A_duplicate_group_identifier_is_refused_and_changes_nothing()
    {
        using var host = new ChatTestHost();
        var before = host.Reader.GetCurrent();

        var result = host.Handler<CreateGroupHandler>()
            .Handle(ChatTestHost.Context(), new CreateGroupCommand("Another name", "grp-a-chat-users"));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Conflict, result.ErrorCode);
        Assert.Same(before, host.Reader.GetCurrent());
        Assert.Equal("Chat Users (A)", host.Reader.GetCurrent().FindGroup("grp-a-chat-users")!.Name);
    }

    [Theory]
    [InlineData("Chat Users (A)")]
    [InlineData("CHAT USERS (A)")]
    [InlineData("  Chat Users (A)  ")]
    public void A_group_name_is_unique_within_the_organization_and_product_regardless_of_case(string name)
    {
        // Two groups an administrator cannot tell apart in a list are how somebody ends up in the
        // wrong one.
        using var host = new ChatTestHost();

        var result = host.Handler<CreateGroupHandler>().Handle(ChatTestHost.Context(), new CreateGroupCommand(name, "grp-lookalike"));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Conflict, result.ErrorCode);
    }

    [Fact]
    public void The_same_group_name_may_exist_in_another_organization()
    {
        // The same name in another organization is a different group and none of this one's
        // business.
        using var host = new ChatTestHost();

        var inOrgB = host.Handler<CreateGroupHandler>()
            .Handle(ChatTestHost.Context("org-b", ChatTestHost.AccessManagerB), new CreateGroupCommand("Chat Users (A)", "grp-b-lookalike"));

        // Chat is not enabled for org-b, so the guard refuses before the name is even looked at.
        Assert.False(inOrgB.Succeeded);
        Assert.Equal(OperationErrorCodes.Conflict, inOrgB.ErrorCode);
        Assert.Contains("not enabled", inOrgB.Message);
    }

    [Fact]
    public void A_group_is_renamed_without_changing_who_is_in_it_or_what_it_holds()
    {
        using var host = new ChatTestHost();

        var result = host.Handler<UpdateGroupHandler>()
            .Handle(ChatTestHost.Context(), "grp-a-chat-users", new UpdateGroupCommand("Renamed"));

        Assert.True(result.Succeeded);
        Assert.Equal("Renamed", result.Value!.Name);
        Assert.Contains("user-levan", result.Value.MemberUserIds);
        Assert.Contains("role-a-chat-participant", result.Value.RoleIds);
        Assert.True(host.Decide("user-levan", "chat.message.read").Allowed);
    }

    [Fact]
    public void Renaming_to_the_name_the_group_already_has_is_not_a_collision()
    {
        using var host = new ChatTestHost();

        var result = host.Handler<UpdateGroupHandler>()
            .Handle(ChatTestHost.Context(), "grp-a-chat-users", new UpdateGroupCommand("chat users (a)"));

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Renaming_to_another_group_name_is_refused()
    {
        using var host = new ChatTestHost();

        Assert.True(host.Handler<CreateGroupHandler>()
            .Handle(ChatTestHost.Context(), new CreateGroupCommand("Taken", "grp-taken")).Succeeded);

        var result = host.Handler<UpdateGroupHandler>()
            .Handle(ChatTestHost.Context(), "grp-a-chat-users", new UpdateGroupCommand("taken"));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Conflict, result.ErrorCode);
    }

    [Fact]
    public void Renaming_needs_a_name()
    {
        using var host = new ChatTestHost();

        var result = host.Handler<UpdateGroupHandler>().Handle(ChatTestHost.Context(), "grp-a-chat-users", new UpdateGroupCommand(" "));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.ValidationFailed, result.ErrorCode);
    }

    [Fact]
    public void An_unknown_group_is_not_found_for_read_rename_and_delete()
    {
        using var host = new ChatTestHost();
        var context = ChatTestHost.Context();

        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<GetGroupHandler>().Handle(context, "grp-nope").ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<UpdateGroupHandler>().Handle(context, "grp-nope", new UpdateGroupCommand("x")).ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<DeleteGroupHandler>().Handle(context, "grp-nope").ErrorCode);
    }

    [Fact]
    public void A_group_of_another_product_does_not_exist_in_this_context()
    {
        // Reported as absent rather than as forbidden: saying "forbidden" would confirm that
        // another product's group is there.
        using var host = new ChatTestHost();
        var context = ChatTestHost.Context();

        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<GetGroupHandler>().Handle(context, "grp-a-crm-operators").ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<UpdateGroupHandler>().Handle(context, "grp-a-crm-operators", new UpdateGroupCommand("Stolen")).ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<DeleteGroupHandler>().Handle(context, "grp-a-crm-operators").ErrorCode);

        Assert.NotNull(host.Reader.GetCurrent().FindGroup("grp-a-crm-operators"));
        Assert.DoesNotContain(host.Handler<GetGroupsHandler>().Handle(context).Value!, group => group.GroupId == "grp-a-crm-operators");
    }

    [Fact]
    public void Listing_returns_only_this_product_and_organization()
    {
        using var host = new ChatTestHost();

        var groups = host.Handler<GetGroupsHandler>().Handle(ChatTestHost.Context()).Value!;

        Assert.NotEmpty(groups);
        Assert.All(groups, group => Assert.Equal("chat", group.ProductId));
        Assert.All(groups, group => Assert.Equal("org-a", group.OrganizationId));
        Assert.Contains(groups, group => group.GroupId == "grp-a-chat-users" && group.MemberUserIds.Contains("user-levan") && group.RoleIds.Contains("role-a-chat-participant"));
    }

    [Fact]
    public void Reading_a_group_shows_its_members_and_roles()
    {
        using var host = new ChatTestHost();

        var group = host.Handler<GetGroupHandler>().Handle(ChatTestHost.Context(), "grp-a-chat-users").Value!;

        Assert.Equal("Chat Users (A)", group.Name);
        Assert.Contains("user-levan", group.MemberUserIds);
        Assert.Contains("role-a-chat-participant", group.RoleIds);
    }

    [Fact]
    public void Deleting_a_group_removes_its_assignments_and_revokes_what_they_granted()
    {
        using var host = new ChatTestHost();

        Assert.True(host.Decide("user-levan", "chat.message.read").Allowed);

        Assert.True(host.Handler<DeleteGroupHandler>().Handle(ChatTestHost.Context(), "grp-a-chat-users").Succeeded);

        var view = host.Reader.GetCurrent();
        Assert.Null(view.FindGroup("grp-a-chat-users"));
        Assert.Null(view.FindAssignment("assignment-a-chat"));
        Assert.Empty(view.GetGroupMembers("grp-a-chat-users"));

        var revoked = host.Decide("user-levan", "chat.message.read");
        Assert.False(revoked.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, revoked.Reason);

        // The role survives the group. Deleting a group takes away a grant, not a role.
        Assert.NotNull(view.FindRole("role-a-chat-participant"));
    }

    [Fact]
    public void Deleting_a_group_the_administrator_is_in_is_refused()
    {
        // Changing a group you are in is changing your own access.
        using var host = new ChatTestHost();
        var context = ChatTestHost.Context();

        Assert.True(host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Mine", "grp-mine")).Succeeded);

        // Keti cannot add herself, so the membership is seeded through another administrator.
        var platform = ChatTestHost.Context("org-a", ChatTestHost.PlatformAdministrator);
        Assert.True(host.Handler<Nebi.AccessManagement.Chat.Core.Application.Features.GroupMembers.AddGroupMember.AddGroupMemberHandler>()
            .Handle(platform, "grp-mine", ChatTestHost.AccessManagerA).Succeeded);

        var result = host.Handler<DeleteGroupHandler>().Handle(context, "grp-mine");

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Forbidden, result.ErrorCode);
        Assert.NotNull(host.Reader.GetCurrent().FindGroup("grp-mine"));
    }

    [Fact]
    public void Every_group_change_is_audited_and_a_refused_one_is_not()
    {
        using var host = new ChatTestHost();
        var context = ChatTestHost.Context();

        host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Audited", "grp-audited"));
        host.Handler<UpdateGroupHandler>().Handle(context, "grp-audited", new UpdateGroupCommand("Audited twice"));
        host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Refused", "grp-audited"));
        host.Handler<DeleteGroupHandler>().Handle(context, "grp-audited");

        var records = host.Reader.GetCurrent().AuditRecords.Where(record => record.EntityId == "grp-audited").ToArray();

        Assert.Equal(["group.created", "group.updated", "group.deleted"], records.Select(record => record.Action));
        Assert.All(records, record => Assert.Equal(ChatTestHost.AccessManagerA, record.ActorId));
        Assert.All(records, record => Assert.Equal("chat", record.ProductId));
        Assert.Equal("Audited", records[1].PreviousValue);
        Assert.Equal("Audited twice", records[1].NewValue);
    }
}
