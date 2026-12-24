using Nebi.AccessManagement.Core.Application.Features.Groups.CreateGroup;
using Nebi.AccessManagement.Core.Application.Features.Groups.RemoveGroupMember;
using Nebi.AccessManagement.Core.PublicContracts;
using Nebi.Authorization.Features.Decide;

namespace Nebi.AccessManagement.UnitTests.Persistence;

/// <summary>
/// Reading and writing the configuration at the same time.
/// </summary>
/// <remarks>
/// The store publishes one whole configuration at a time. A reader holds a view that cannot
/// change underneath it, and a writer swaps in a new one with a single assignment. These tests
/// check both halves of that claim.
/// </remarks>
public class ConcurrencyTests
{
    [Fact]
    public void A_held_view_does_not_change_when_a_commit_lands()
    {
        using var host = new AccessManagementTestHost();

        var before = host.Reader.GetCurrent();
        var membersBefore = before.GetGroupMembers("grp-a-crm-operators").Count;

        Assert.True(host.Handler<RemoveGroupMemberHandler>()
            .Handle(AccessManagementTestHost.Context("crm", "org-a"), "grp-a-crm-operators", "user-nino")
            .Succeeded);

        // The view taken before the commit still answers from the configuration it was built on.
        Assert.Equal(membersBefore, before.GetGroupMembers("grp-a-crm-operators").Count);

        var after = host.Reader.GetCurrent();
        Assert.Equal(membersBefore - 1, after.GetGroupMembers("grp-a-crm-operators").Count);
        Assert.Equal(before.Revision + 1, after.Revision);
    }

    [Fact]
    public async Task Concurrent_commits_all_apply_and_none_is_lost()
    {
        using var host = new AccessManagementTestHost();
        var context = AccessManagementTestHost.Context("crm", "org-a");

        const int count = 40;

        await Task.WhenAll(Enumerable.Range(0, count).Select(index => Task.Run(() =>
            host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupRequest($"Group {index}", $"grp-{index}")))));

        var view = host.Reader.GetCurrent();

        // Writers serialise, so every change is applied on top of the previous one. A lost update
        // would show up as a missing group or a revision that did not advance far enough.
        Assert.All(Enumerable.Range(0, count), index => Assert.NotNull(view.FindGroup($"grp-{index}")));
        Assert.Equal(1 + count, view.Revision);
        Assert.Equal(count, view.AuditRecords.Count(record => record.Action == "group.created"));
    }

    [Fact]
    public async Task Decisions_taken_while_configuration_changes_are_each_internally_consistent()
    {
        using var host = new AccessManagementTestHost();
        var context = AccessManagementTestHost.Context("crm", "org-a");
        var decisions = host.Handler<IAuthorizationDecisionService>();

        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(400));
        var observed = new System.Collections.Concurrent.ConcurrentBag<bool>();

        var reader = Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                observed.Add(decisions.Decide(new AuthorizationDecisionInput
                {
                    UserId = "user-nino",
                    OrganizationId = "org-a",
                    ProductId = "crm",
                    PermissionKey = "crm.customer.list"
                }).Allowed);
            }
        });

        var writer = Task.Run(() =>
        {
            var index = 0;
            while (!stop.IsCancellationRequested)
            {
                host.Handler<CreateGroupHandler>()
                    .Handle(context, new CreateGroupRequest($"Churn {index}", $"grp-churn-{index++}"));
            }
        });

        await Task.WhenAll(reader, writer);

        // The commits never touch Nino's CRM access, so every decision taken during the churn
        // must have seen a configuration in which she still had it. A torn read would show up
        // here as a spurious denial.
        Assert.NotEmpty(observed);
        Assert.All(observed, allowed => Assert.True(allowed));
    }

    [Fact]
    public void A_refused_commit_advances_nothing()
    {
        using var host = new AccessManagementTestHost();
        var context = AccessManagementTestHost.Context("crm", "org-a");

        host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupRequest("First", "grp-only-once"));

        var afterFirst = host.Reader.GetCurrent();

        var duplicate = host.Handler<CreateGroupHandler>()
            .Handle(context, new CreateGroupRequest("Again", "grp-only-once"));

        Assert.False(duplicate.Succeeded);

        var afterSecond = host.Reader.GetCurrent();

        Assert.Equal(afterFirst.Revision, afterSecond.Revision);
        Assert.Same(afterFirst, afterSecond);
        Assert.Equal("First", afterSecond.FindGroup("grp-only-once")!.Name);
    }

    [Fact]
    public void The_configuration_and_its_audit_record_are_published_together()
    {
        using var host = new AccessManagementTestHost();
        var context = AccessManagementTestHost.Context("crm", "org-a");

        host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupRequest("Atomic", "grp-atomic"));

        var view = host.Reader.GetCurrent();

        // One view carries both, so there is no window in which the change exists without its
        // record, or the record without the change.
        Assert.NotNull(view.FindGroup("grp-atomic"));
        Assert.Contains(view.AuditRecords, record => record.EntityId == "grp-atomic" && record.Action == "group.created");
    }

    [Fact]
    public void Both_modules_read_the_same_store()
    {
        // Not two copies kept in step: one authoritative state, read through two contracts.
        using var host = new AccessManagementTestHost();

        var reader = host.Handler<IAccessConfigurationReader>();
        var decisions = host.Handler<IAuthorizationDecisionService>();

        Assert.True(decisions.Decide(Ask("crm.customer.list")).Allowed);

        host.Handler<RemoveGroupMemberHandler>()
            .Handle(AccessManagementTestHost.Context("crm", "org-a"), "grp-a-crm-operators", "user-nino");

        Assert.Empty(reader.GetCurrent().GetAssignments("user-nino", "org-a", "crm"));
        Assert.False(decisions.Decide(Ask("crm.customer.list")).Allowed);
    }

    private static AuthorizationDecisionInput Ask(string permissionKey) => new()
    {
        UserId = "user-nino",
        OrganizationId = "org-a",
        ProductId = "crm",
        PermissionKey = permissionKey
    };
}
