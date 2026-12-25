using EntityStatus = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Tikito.Core.Application.Features.GroupMembers.RemoveGroupMember;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Groups.CreateGroup;
using Nebi.AccessManagement.Tikito.UnitTests.Fixtures;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;

namespace Nebi.AccessManagement.Tikito.UnitTests.Application;

/// <summary>
/// Reading and writing the configuration at the same time, through Tikito's own use cases.
/// </summary>
/// <remarks>
/// The store publishes one whole configuration at a time. A reader holds a view that cannot
/// change underneath it, and a writer swaps in a new one with a single assignment. These tests
/// check both halves of that claim from Tikito's side of the port.
/// </remarks>
public class ConcurrencyTests
{
    [Fact]
    public void A_held_view_does_not_change_when_a_commit_lands()
    {
        using var host = new TikitoTestHost();

        var before = host.Reader.GetCurrent();
        var membersBefore = before.GetGroupMembers("grp-a-tikito-operators").Count;

        Assert.True(host.Handler<RemoveGroupMemberHandler>().Handle(TikitoTestHost.Context(), "grp-a-tikito-operators", "user-giorgi").Succeeded);

        Assert.Equal(membersBefore, before.GetGroupMembers("grp-a-tikito-operators").Count);

        var after = host.Reader.GetCurrent();
        Assert.Equal(membersBefore - 1, after.GetGroupMembers("grp-a-tikito-operators").Count);
        Assert.Equal(before.Revision + 1, after.Revision);
    }

    [Fact]
    public async Task Concurrent_commits_all_apply_and_none_is_lost()
    {
        using var host = new TikitoTestHost();
        var context = TikitoTestHost.Context();
        const int count = 40;

        await Task.WhenAll(Enumerable.Range(0, count).Select(index => Task.Run(() =>
            host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand($"Group {index}", $"grp-{index}")))));

        var view = host.Reader.GetCurrent();

        Assert.All(Enumerable.Range(0, count), index => Assert.NotNull(view.FindGroup($"grp-{index}")));
        Assert.Equal(1 + count, view.Revision);
        Assert.Equal(count, view.AuditRecords.Count(record => record.Action == "group.created"));
    }

    [Fact]
    public async Task Decisions_taken_while_configuration_changes_are_each_internally_consistent()
    {
        using var host = new TikitoTestHost();
        var context = TikitoTestHost.Context();

        // A fixed amount of work rather than a fixed slice of the clock: under a loaded machine a
        // 400 ms window can end before the reader is ever scheduled, which says nothing about the
        // store. The reader takes a known number of decisions; the writer churns until it is done.
        const int decisions = 2000;
        var observed = new System.Collections.Concurrent.ConcurrentBag<bool>();
        var readerDone = 0;

        var reader = Task.Run(() =>
        {
            for (var taken = 0; taken < decisions; taken++)
            {
                observed.Add(host.Holds("user-giorgi", "tikito.ticket.list").Allowed);
            }

            Volatile.Write(ref readerDone, 1);
        });

        var writer = Task.Run(() =>
        {
            var index = 0;
            while (Volatile.Read(ref readerDone) == 0)
            {
                host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand($"Churn {index}", $"grp-churn-{index++}"));
            }
        });

        await Task.WhenAll(reader, writer);

        // The commits never touch the member's access, so every decision taken during the churn
        // must have seen a configuration in which they still had it.
        Assert.Equal(decisions, observed.Count);
        Assert.All(observed, allowed => Assert.True(allowed));
    }

    [Fact]
    public void A_refused_commit_advances_nothing()
    {
        using var host = new TikitoTestHost();
        var context = TikitoTestHost.Context();

        host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("First", "grp-only-once"));
        var afterFirst = host.Reader.GetCurrent();

        Assert.False(host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Again", "grp-only-once")).Succeeded);

        var afterSecond = host.Reader.GetCurrent();
        Assert.Same(afterFirst, afterSecond);
        Assert.Equal("First", afterSecond.FindGroup("grp-only-once")!.Name);
    }

    [Fact]
    public void The_configuration_and_its_audit_record_are_published_together()
    {
        using var host = new TikitoTestHost();

        host.Handler<CreateGroupHandler>().Handle(TikitoTestHost.Context(), new CreateGroupCommand("Atomic", "grp-atomic"));

        var view = host.Reader.GetCurrent();
        Assert.NotNull(view.FindGroup("grp-atomic"));
        Assert.Contains(view.AuditRecords, record => record.EntityId == "grp-atomic" && record.Action == "group.created");
    }

    [Fact]
    public void The_engine_reads_the_same_store_this_product_writes()
    {
        // Not two copies kept in step: one authoritative state, read through two contracts.
        using var host = new TikitoTestHost();

        Assert.True(host.Holds("user-giorgi", "tikito.ticket.list").Allowed);

        host.Handler<RemoveGroupMemberHandler>().Handle(TikitoTestHost.Context(), "grp-a-tikito-operators", "user-giorgi");

        Assert.Empty(host.Reader.GetCurrent().GetAssignments("user-giorgi", "org-a", "tikito"));
        Assert.False(host.Holds("user-giorgi", "tikito.ticket.list").Allowed);
    }
}
