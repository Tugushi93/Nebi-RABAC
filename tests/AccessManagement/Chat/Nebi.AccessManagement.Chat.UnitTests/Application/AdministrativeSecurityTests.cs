using EntityStatus = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus;
using Nebi.AccessManagement.Chat.Core.Application.Abstractions;
using Nebi.AccessManagement.Chat.Core.Application.Features.Audit.GetAudit;
using Nebi.AccessManagement.Chat.Core.Application.Features.Groups.CreateGroup;
using Nebi.AccessManagement.Chat.Core.Application.Features.Groups.GetGroups;
using Nebi.AccessManagement.Chat.Core.Application;
using Nebi.AccessManagement.Chat.UnitTests.Fixtures;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;

namespace Nebi.AccessManagement.Chat.UnitTests.Application;

/// <summary>
/// Who may administer Chat.
/// </summary>
/// <remarks>
/// The Access Management API is protected by the access model it manages. An administrator holds
/// an access.* permission through an ordinary group, role and assignment in the access product.
/// These tests check that the Chat surface is not open to any authenticated caller, that it
/// refuses the right things in the right order, and that an administrator cannot widen their own
/// access.
/// </remarks>
public class AdministrativeSecurityTests
{
    [Fact]
    public void An_authenticated_user_without_administrative_rights_cannot_read()
    {
        using var host = new ChatTestHost();

        var result = host.Handler<GetGroupsHandler>().Handle(ChatTestHost.Context("org-a", ChatTestHost.NonAdministrator));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Forbidden, result.ErrorCode);
    }

    [Fact]
    public void An_authenticated_user_without_administrative_rights_cannot_write()
    {
        using var host = new ChatTestHost();

        var result = host.Handler<CreateGroupHandler>()
            .Handle(ChatTestHost.Context("org-a", ChatTestHost.NonAdministrator), new CreateGroupCommand("Should not exist", "grp-should-not-exist"));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Forbidden, result.ErrorCode);
        Assert.Null(host.Reader.GetCurrent().FindGroup("grp-should-not-exist"));
    }

    [Fact]
    public void A_request_with_no_actor_is_unauthenticated_rather_than_forbidden()
    {
        using var host = new ChatTestHost();

        var result = host.Handler<GetGroupsHandler>().Handle(ChatTestHost.Context("org-a", actorId: ""));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Unauthenticated, result.ErrorCode);
    }

    [Fact]
    public void An_administrator_of_one_organization_cannot_administer_another()
    {
        // Keti administers org-a. org-b is not hers, whatever she is trying to do there.
        using var host = new ChatTestHost();
        var orgB = ChatTestHost.Context("org-b", ChatTestHost.AccessManagerA);

        var read = host.Handler<GetGroupsHandler>().Handle(orgB);
        var write = host.Handler<CreateGroupHandler>().Handle(orgB, new CreateGroupCommand("Cross organization", "grp-cross-org"));

        // Chat is not enabled for org-b, which is refused before her rights are consulted. Either
        // way she gets nothing.
        Assert.False(read.Succeeded);
        Assert.False(write.Succeeded);
        Assert.Null(host.Reader.GetCurrent().FindGroup("grp-cross-org"));
    }

    [Fact]
    public void A_product_the_organization_does_not_have_cannot_be_administered_even_by_its_own_administrator()
    {
        // Chat is enabled for org-a only. Vato administers org-b, and that is not enough.
        using var host = new ChatTestHost();

        var result = host.Handler<GetGroupsHandler>().Handle(ChatTestHost.Context("org-b", ChatTestHost.AccessManagerB));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Conflict, result.ErrorCode);
        Assert.Contains("not enabled", result.Message);
    }

    [Fact]
    public void A_platform_administrator_may_administer_any_organization()
    {
        using var host = new ChatTestHost();

        Assert.True(host.Handler<GetGroupsHandler>().Handle(ChatTestHost.Context("org-a", ChatTestHost.PlatformAdministrator)).Succeeded);
        Assert.True(host.Handler<CreateGroupHandler>()
            .Handle(ChatTestHost.Context("org-a", ChatTestHost.PlatformAdministrator), new CreateGroupCommand("By platform", "grp-by-platform")).Succeeded);
    }

    [Fact]
    public void An_unknown_organization_is_reported_as_absent_rather_than_forbidden()
    {
        // Identifiers are not secret; administrative rights are.
        using var host = new ChatTestHost();

        var result = host.Handler<GetGroupsHandler>().Handle(ChatTestHost.Context("org-nope"));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.NotFound, result.ErrorCode);
    }

    [Fact]
    public void A_disabled_organization_cannot_be_administered_except_by_the_platform()
    {
        // org-c is seeded disabled. Recovery is precisely the platform administrator's job.
        using var host = new ChatTestHost(TestSeed.With(tables => tables with
        {
            OrganizationProducts = [.. tables.OrganizationProducts, new OrganizationProduct("org-c", "chat", EntityStatus.Active)]
        }));

        var byPlatform = host.Handler<GetGroupsHandler>().Handle(ChatTestHost.Context("org-c", ChatTestHost.PlatformAdministrator));
        var byKeti = host.Handler<GetGroupsHandler>().Handle(ChatTestHost.Context("org-c", ChatTestHost.AccessManagerA));

        Assert.True(byPlatform.Succeeded);
        Assert.Equal(OperationErrorCodes.Conflict, byKeti.ErrorCode);
    }

    [Fact]
    public void A_globally_disabled_product_cannot_be_administered_except_by_the_platform()
    {
        using var host = new ChatTestHost(TestSeed.WithChatDisabledGlobally());

        var byPlatform = host.Handler<GetGroupsHandler>().Handle(ChatTestHost.Context("org-a", ChatTestHost.PlatformAdministrator));
        var byKeti = host.Handler<GetGroupsHandler>().Handle(ChatTestHost.Context("org-a", ChatTestHost.AccessManagerA));

        Assert.True(byPlatform.Succeeded);
        Assert.Equal(OperationErrorCodes.Conflict, byKeti.ErrorCode);
        Assert.Contains("disabled", byKeti.Message);
    }

    [Fact]
    public void A_product_not_enabled_for_the_organization_cannot_be_administered_except_by_the_platform()
    {
        using var host = new ChatTestHost(TestSeed.WithoutProductIn("org-a"));

        var byPlatform = host.Handler<GetGroupsHandler>().Handle(ChatTestHost.Context("org-a", ChatTestHost.PlatformAdministrator));
        var byKeti = host.Handler<GetGroupsHandler>().Handle(ChatTestHost.Context("org-a", ChatTestHost.AccessManagerA));

        Assert.True(byPlatform.Succeeded);
        Assert.Equal(OperationErrorCodes.Conflict, byKeti.ErrorCode);
        Assert.Contains("not enabled", byKeti.Message);
    }

    [Fact]
    public void An_auditor_can_read_but_not_write()
    {
        // Read without write is a real distinction, not a label: the two use different keys. The
        // auditor is wired up in the configuration: the access product is platform-managed and
        // has no product surface, so an auditor arrives the way the seed arrives, as rows.
        using var host = new ChatTestHost(TestSeed.With(tables => tables with
        {
            Groups = [.. tables.Groups, new Group("grp-a-auditors", "Auditors", "access", "org-a")],
            Assignments = [.. tables.Assignments, new Assignment("assignment-a-auditor", "org-a", "grp-a-auditors", "role-a-access-auditor")],
            GroupMemberships = [.. tables.GroupMemberships, new GroupMembership("mem-bidzina-a", "grp-a-auditors")]
        }));
        var context = ChatTestHost.Context("org-a", "user-bidzina");

        Assert.True(host.Handler<GetGroupsHandler>().Handle(context).Succeeded);
        Assert.True(host.Handler<GetAuditHandler>().Handle(context, new GetAuditQuery()).Succeeded);

        var write = host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Nope", "grp-nope"));
        Assert.False(write.Succeeded);
        Assert.Equal(OperationErrorCodes.Forbidden, write.ErrorCode);
    }

    [Fact]
    public void The_guard_refuses_a_group_the_actor_is_in_and_allows_one_they_are_not()
    {
        using var host = new ChatTestHost();
        var view = host.Reader.GetCurrent();

        var own = AccessContextGuard.RefuseSelfGrant(view, ChatTestHost.AccessManagerA, "grp-a-access-managers");
        var other = AccessContextGuard.RefuseSelfGrant(view, ChatTestHost.AccessManagerA, "grp-a-chat-users");

        Assert.Equal(OperationErrorCodes.Forbidden, own.ErrorCode);
        Assert.True(other.Succeeded);
    }

    [Fact]
    public void The_product_is_not_an_input()
    {
        // The request context has no product field to set. Whatever a caller sends, a Chat
        // handler acts on Chat.
        var context = ChatTestHost.Context();

        Assert.Equal("chat", context.ProductId);
        Assert.DoesNotContain(typeof(ChatRequestContext).GetProperties(), property => property.Name == "ProductId" && property.CanWrite);
        Assert.Equal("chat", context.ToCommitContext().ProductId);
    }
}
