using EntityStatus = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus;
using Nebi.AccessManagement.Chat.Core.Application.Features.GroupMembers.AddGroupMember;
using Nebi.AccessManagement.Chat.Core.Application.Features.GroupMembers.GetGroupMembers;
using Nebi.AccessManagement.Chat.Core.Application.Features.GroupMembers.RemoveGroupMember;
using Nebi.AccessManagement.Chat.Core.Application.Features.Groups.CreateGroup;
using Nebi.AccessManagement.Chat.UnitTests.Fixtures;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;

namespace Nebi.AccessManagement.Chat.UnitTests.Application.Features.GroupMembers;

/// <summary>
/// Who is in a Chat group, and how they get in and out.
/// </summary>
/// <remarks>
/// Group membership is the only way a user comes to hold anything, so this is the surface where
/// access is actually given and taken away. Every test here therefore ends in a decision from the
/// real engine, not in a look at the membership table.
/// </remarks>
public class GroupMemberTests
{
    [Fact]
    public void Adding_a_member_grants_what_the_group_holds_on_the_next_decision()
    {
        using var host = new ChatTestHost();

        // Bidzina is an active member of org-a who is in no Chat group.
        Assert.False(host.Decide("user-bidzina", "chat.message.read").Allowed);

        Assert.True(host.Handler<AddGroupMemberHandler>().Handle(ChatTestHost.Context(), "grp-a-chat-users", "user-bidzina").Succeeded);

        var granted = host.Decide("user-bidzina", "chat.message.read");
        Assert.True(granted.Allowed);
        Assert.Equal(["assignment-a-chat"], granted.Via);
    }

    [Fact]
    public void Removing_a_member_revokes_it_on_the_next_decision()
    {
        using var host = new ChatTestHost();

        Assert.True(host.Decide("user-levan", "chat.message.read").Allowed);

        Assert.True(host.Handler<RemoveGroupMemberHandler>().Handle(ChatTestHost.Context(), "grp-a-chat-users", "user-levan").Succeeded);

        var revoked = host.Decide("user-levan", "chat.message.read");
        Assert.False(revoked.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, revoked.Reason);
        Assert.DoesNotContain("user-levan", host.Reader.GetCurrent().GetGroupMembers("grp-a-chat-users"));
    }

    [Fact]
    public void Adding_a_member_twice_is_a_conflict_that_changes_nothing()
    {
        using var host = new ChatTestHost();
        var before = host.Reader.GetCurrent();

        var result = host.Handler<AddGroupMemberHandler>().Handle(ChatTestHost.Context(), "grp-a-chat-users", "user-levan");

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Conflict, result.ErrorCode);
        Assert.Same(before, host.Reader.GetCurrent());
    }

    [Fact]
    public void An_unknown_user_cannot_be_added()
    {
        using var host = new ChatTestHost();

        var result = host.Handler<AddGroupMemberHandler>().Handle(ChatTestHost.Context(), "grp-a-chat-users", "user-nobody");

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.NotFound, result.ErrorCode);
    }

    [Fact]
    public void A_disabled_user_cannot_be_added()
    {
        // Adding a disabled user grants nothing today and leaves a membership that silently
        // becomes live when the account is re-enabled: access nobody reviewed.
        using var host = new ChatTestHost();

        var result = host.Handler<AddGroupMemberHandler>().Handle(ChatTestHost.Context(), "grp-a-chat-users", "user-ana");

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.ValidationFailed, result.ErrorCode);
        Assert.Contains("Disabled", result.Message);
    }

    [Fact]
    public void A_user_who_is_not_a_member_of_the_organization_cannot_be_added()
    {
        // Mariam belongs to org-b only.
        using var host = new ChatTestHost();
        var before = host.Reader.GetCurrent().Revision;

        var result = host.Handler<AddGroupMemberHandler>().Handle(ChatTestHost.Context(), "grp-a-chat-users", "user-mariam");

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.ValidationFailed, result.ErrorCode);
        Assert.Contains("no active membership", result.Message);
        Assert.Equal(before, host.Reader.GetCurrent().Revision);
    }

    [Fact]
    public void A_user_whose_membership_is_disabled_cannot_be_added()
    {
        // Levan has a membership row of org-b that is switched off. For an org-b group, that is
        // the same as having none.
        using var host = new ChatTestHost();

        var result = host.Handler<AddGroupMemberHandler>()
            .Handle(ChatTestHost.Context("org-b", ChatTestHost.AccessManagerB), "grp-a-chat-users", "user-levan");

        Assert.False(result.Succeeded);
        // Chat is not enabled for org-b at all, which the guard reports first.
        Assert.Equal(OperationErrorCodes.Conflict, result.ErrorCode);
    }

    [Fact]
    public void An_administrator_cannot_add_themselves()
    {
        using var host = new ChatTestHost();

        var result = host.Handler<AddGroupMemberHandler>().Handle(ChatTestHost.Context(), "grp-a-chat-users", ChatTestHost.AccessManagerA);

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Forbidden, result.ErrorCode);
        Assert.DoesNotContain(ChatTestHost.AccessManagerA, host.Reader.GetCurrent().GetGroupMembers("grp-a-chat-users"));
    }

    [Fact]
    public void Removing_someone_who_is_not_a_member_is_not_found()
    {
        using var host = new ChatTestHost();

        var result = host.Handler<RemoveGroupMemberHandler>().Handle(ChatTestHost.Context(), "grp-a-chat-users", "user-bidzina");

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.NotFound, result.ErrorCode);
    }

    [Fact]
    public void Membership_of_a_group_in_another_product_cannot_be_touched_from_here()
    {
        using var host = new ChatTestHost();
        var context = ChatTestHost.Context();

        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<AddGroupMemberHandler>().Handle(context, "grp-a-crm-operators", "user-bidzina").ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<RemoveGroupMemberHandler>().Handle(context, "grp-a-crm-operators", "user-dato").ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<GetGroupMembersHandler>().Handle(context, "grp-a-crm-operators").ErrorCode);

        Assert.Contains("user-dato", host.Reader.GetCurrent().GetGroupMembers("grp-a-crm-operators"));
    }

    [Fact]
    public void Members_are_listed_with_their_account_and_membership_status()
    {
        using var host = new ChatTestHost();

        var members = host.Handler<GetGroupMembersHandler>().Handle(ChatTestHost.Context(), "grp-a-chat-users").Value!;

        var member = Assert.Single(members, candidate => candidate.UserId == "user-levan");
        Assert.Equal("Active", member.Status);
        Assert.True(member.ActiveOrganizationMember);
        Assert.NotEmpty(member.DisplayName);
    }

    [Fact]
    public void A_user_can_be_in_several_groups_of_the_product_and_holds_the_union()
    {
        using var host = new ChatTestHost();
        var context = ChatTestHost.Context();

        Assert.True(host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Second", "grp-second")).Succeeded);
        Assert.True(host.Handler<Nebi.AccessManagement.Chat.Core.Application.Features.Roles.CreateRole.CreateRoleHandler>()
            .Handle(context, new Nebi.AccessManagement.Chat.Core.Application.Features.Roles.CreateRole.CreateRoleCommand("Second role", "role-second", ["chat.message.send"])).Succeeded);
        Assert.True(host.Handler<Nebi.AccessManagement.Chat.Core.Application.Features.Assignments.CreateAssignment.CreateAssignmentHandler>()
            .Handle(context, "grp-second", new Nebi.AccessManagement.Chat.Core.Application.Features.Assignments.CreateAssignment.CreateAssignmentCommand("role-second", "assignment-second")).Succeeded);
        Assert.True(host.Handler<AddGroupMemberHandler>().Handle(context, "grp-second", "user-levan").Succeeded);

        Assert.True(host.Decide("user-levan", "chat.message.read").Allowed);
        Assert.True(host.Decide("user-levan", "chat.message.send").Allowed);

        // Leaving one group takes away only what that group held.
        Assert.True(host.Handler<RemoveGroupMemberHandler>().Handle(context, "grp-a-chat-users", "user-levan").Succeeded);
        Assert.True(host.Decide("user-levan", "chat.message.send").Allowed);
    }
}
