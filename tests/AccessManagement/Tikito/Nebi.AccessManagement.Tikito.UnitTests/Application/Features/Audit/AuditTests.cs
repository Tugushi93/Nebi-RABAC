using EntityStatus = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Audit.GetAudit;
using Nebi.AccessManagement.Tikito.Core.Application.Features.GroupMembers.AddGroupMember;
using Nebi.AccessManagement.Tikito.Core.Application.Features.GroupMembers.RemoveGroupMember;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Groups.CreateGroup;
using Nebi.AccessManagement.Tikito.UnitTests.Fixtures;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;

namespace Nebi.AccessManagement.Tikito.UnitTests.Application.Features.Audit;

/// <summary>The Tikito administrative change history.</summary>
public class AuditTests
{
    [Fact]
    public void Every_successful_change_is_in_the_history_with_actor_and_correlation()
    {
        using var host = new TikitoTestHost();
        var context = TikitoTestHost.Context();

        host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Audited", "grp-audited"));
        host.Handler<RemoveGroupMemberHandler>().Handle(context, "grp-a-tikito-operators", "user-giorgi");

        var audit = host.Handler<GetAuditHandler>().Handle(context, new GetAuditQuery()).Value!;

        Assert.Contains(audit, record => record.Action == "group.created" && record.EntityId == "grp-audited");
        Assert.Contains(audit, record => record.Action == "group.member.removed" && record.PreviousValue == "user-giorgi");
        Assert.All(audit, record =>
        {
            Assert.Equal(TikitoTestHost.AccessManagerA, record.ActorId);
            Assert.Equal("test-correlation", record.CorrelationId);
            Assert.Equal("tikito", record.ProductId);
            Assert.Equal("org-a", record.OrganizationId);
            Assert.NotEqual(default, record.TimestampUtc);
        });
    }

    [Fact]
    public void A_refused_change_leaves_no_record_and_no_effect()
    {
        using var host = new TikitoTestHost();
        var context = TikitoTestHost.Context();
        var before = host.Reader.GetCurrent().Revision;

        var result = host.Handler<AddGroupMemberHandler>().Handle(context, "grp-a-tikito-operators", "user-mariam");

        Assert.False(result.Succeeded);
        Assert.Equal(before, host.Reader.GetCurrent().Revision);
        Assert.DoesNotContain(host.Handler<GetAuditHandler>().Handle(context, new GetAuditQuery()).Value!, record => record.NewValue == "user-mariam");
    }

    [Fact]
    public void The_history_is_newest_first_and_bounded()
    {
        using var host = new TikitoTestHost();
        var context = TikitoTestHost.Context();

        for (var i = 0; i < 5; i++)
        {
            host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand($"Group {i}", $"grp-{i}"));
        }

        var page = host.Handler<GetAuditHandler>().Handle(context, new GetAuditQuery(3)).Value!;

        Assert.Equal(3, page.Count);
        Assert.Equal("grp-4", page[0].EntityId);
        Assert.True(page.Zip(page.Skip(1)).All(pair => pair.First.TimestampUtc >= pair.Second.TimestampUtc));
    }

    [Fact]
    public void The_history_of_another_product_or_organization_is_not_shown()
    {
        using var host = new TikitoTestHost();

        var audit = host.Handler<GetAuditHandler>().Handle(TikitoTestHost.Context(), new GetAuditQuery()).Value!;

        Assert.All(audit, record => Assert.Equal("tikito", record.ProductId));
        Assert.All(audit, record => Assert.Equal("org-a", record.OrganizationId));
    }
}
