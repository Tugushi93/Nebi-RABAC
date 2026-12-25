using EntityStatus = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus;
using Nebi.AccessManagement.CRM.Core.Application.Features.Audit.GetAudit;
using Nebi.AccessManagement.CRM.Core.Application.Features.GroupMembers.AddGroupMember;
using Nebi.AccessManagement.CRM.Core.Application.Features.GroupMembers.RemoveGroupMember;
using Nebi.AccessManagement.CRM.Core.Application.Features.Groups.CreateGroup;
using Nebi.AccessManagement.CRM.UnitTests.Fixtures;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;

namespace Nebi.AccessManagement.CRM.UnitTests.Application.Features.Audit;

/// <summary>The CRM administrative change history.</summary>
public class AuditTests
{
    [Fact]
    public void Every_successful_change_is_in_the_history_with_actor_and_correlation()
    {
        using var host = new CrmTestHost();
        var context = CrmTestHost.Context();

        host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Audited", "grp-audited"));
        host.Handler<RemoveGroupMemberHandler>().Handle(context, "grp-a-crm-operators", "user-nino");

        var audit = host.Handler<GetAuditHandler>().Handle(context, new GetAuditQuery()).Value!;

        Assert.Contains(audit, record => record.Action == "group.created" && record.EntityId == "grp-audited");
        Assert.Contains(audit, record => record.Action == "group.member.removed" && record.PreviousValue == "user-nino");
        Assert.All(audit, record =>
        {
            Assert.Equal(CrmTestHost.AccessManagerA, record.ActorId);
            Assert.Equal("test-correlation", record.CorrelationId);
            Assert.Equal("crm", record.ProductId);
            Assert.Equal("org-a", record.OrganizationId);
            Assert.NotEqual(default, record.TimestampUtc);
        });
    }

    [Fact]
    public void A_refused_change_leaves_no_record_and_no_effect()
    {
        using var host = new CrmTestHost();
        var context = CrmTestHost.Context();
        var before = host.Reader.GetCurrent().Revision;

        var result = host.Handler<AddGroupMemberHandler>().Handle(context, "grp-a-crm-operators", "user-mariam");

        Assert.False(result.Succeeded);
        Assert.Equal(before, host.Reader.GetCurrent().Revision);
        Assert.DoesNotContain(host.Handler<GetAuditHandler>().Handle(context, new GetAuditQuery()).Value!, record => record.NewValue == "user-mariam");
    }

    [Fact]
    public void The_history_is_newest_first_and_bounded()
    {
        using var host = new CrmTestHost();
        var context = CrmTestHost.Context();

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
        using var host = new CrmTestHost();

        var audit = host.Handler<GetAuditHandler>().Handle(CrmTestHost.Context(), new GetAuditQuery()).Value!;

        Assert.All(audit, record => Assert.Equal("crm", record.ProductId));
        Assert.All(audit, record => Assert.Equal("org-a", record.OrganizationId));
    }
}
