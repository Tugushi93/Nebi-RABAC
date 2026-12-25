using EntityStatus = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus;
using Nebi.AccessManagement.Chat.Core.Application.Features.Users.GetUserAccess;
using Nebi.AccessManagement.Chat.Core.Application.Features.Users.GetUsers;
using Nebi.AccessManagement.Chat.UnitTests.Fixtures;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;

namespace Nebi.AccessManagement.Chat.UnitTests.Application.Features.Users;

/// <summary>Who reaches Chat in an organization, and what one of them has.</summary>
public class UserTests
{
    [Fact]
    public void Product_users_are_those_with_a_group_in_this_product_and_organization()
    {
        using var host = new ChatTestHost();

        var users = host.Handler<GetUsersHandler>().Handle(ChatTestHost.Context()).Value!;

        var member = Assert.Single(users, user => user.UserId == "user-levan");
        Assert.Contains("grp-a-chat-users", member.GroupIds);
        Assert.DoesNotContain(users, user => user.UserId == "user-dato");
        Assert.DoesNotContain(users, user => user.UserId == ChatTestHost.AccessManagerA);
        Assert.Equal(users.OrderBy(user => user.UserId, StringComparer.Ordinal), users);
    }

    [Fact]
    public void User_access_shows_the_assignment_a_key_came_through()
    {
        using var host = new ChatTestHost();

        var access = host.Handler<GetUserAccessHandler>().Handle(ChatTestHost.Context(), "user-levan").Value!;

        Assert.Equal("chat", access.ProductId);
        Assert.Equal("org-a", access.OrganizationId);
        var assignment = Assert.Single(access.Assignments, candidate => candidate.AssignmentId == "assignment-a-chat");
        Assert.Equal("grp-a-chat-users", assignment.GroupId);
        Assert.Equal("role-a-chat-participant", assignment.RoleId);
        Assert.Contains("chat.message.read", assignment.PermissionKeys);
    }

    [Fact]
    public void An_unknown_user_is_not_found_rather_than_reported_as_holding_nothing()
    {
        using var host = new ChatTestHost();

        var result = host.Handler<GetUserAccessHandler>().Handle(ChatTestHost.Context(), "user-nobody");

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.NotFound, result.ErrorCode);
    }

    [Fact]
    public void Access_reported_here_never_carries_another_product_keys()
    {
        using var host = new ChatTestHost();

        var access = host.Handler<GetUserAccessHandler>().Handle(ChatTestHost.Context(), "user-levan").Value!;

        Assert.All(access.ConfiguredPermissions, key => Assert.StartsWith("chat.", key));
        Assert.All(access.EffectivePermissions, key => Assert.StartsWith("chat.", key));
    }
}
