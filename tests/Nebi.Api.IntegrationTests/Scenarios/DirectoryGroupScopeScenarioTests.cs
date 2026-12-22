using Nebi.Api.IntegrationTests.Infrastructure;

namespace Nebi.Api.IntegrationTests.Scenarios;

/// <summary>
/// Directory Group scope, asked the way a product gateway asks it: over HTTP, through
/// <c>POST /authz/decide</c>.
/// </summary>
/// <remarks>
/// The engine tests already pin the evaluation. What these add is that the same answers survive
/// the HTTP contract — the decision endpoint is now the only way a product learns anything, so
/// the wire answer is the one that matters.
/// </remarks>
public class DirectoryGroupScopeScenarioTests : IAsyncLifetime
{
    private readonly NebiApiTestEnvironment _environment = new();

    public Task InitializeAsync() => _environment.InitializeAsync();

    public Task DisposeAsync() => _environment.DisposeAsync();

    [Fact]
    public async Task A_unit_scope_allows_its_own_people_and_refuses_a_child_unit()
    {
        // Rusudan's grant names dg-a-engineering: Engineering's own members only.
        var own = await Update("user-rusudan", "emp-a-eng-1");

        Assert.True(own.Allowed);
        Assert.Equal(["grant-a-hr-eng-unit"], own.Via);

        var child = await Update("user-rusudan", "emp-a-platform-1");

        Assert.False(child.Allowed);
        Assert.Equal("target_outside_scope", child.Reason);
    }

    [Fact]
    public async Task A_unit_with_descendants_scope_allows_the_child_unit()
    {
        // Same scope kind, same permission, different prepared group: the directory expanded the
        // descendants into dg-a-engineering-tree before publishing it.
        var answer = await Update("user-vano", "emp-a-platform-1");

        Assert.True(answer.Allowed);
        Assert.Equal(["grant-a-hr-eng-tree"], answer.Via);
    }

    [Fact]
    public async Task A_group_scope_allows_a_member_and_refuses_a_non_member()
    {
        var member = await Update("user-mindia", "emp-a-it-1");

        Assert.True(member.Allowed);

        // Same unit as a member of the leadership circle, but not in the circle.
        var nonMember = await Update("user-mindia", "emp-a-finance-2");

        Assert.False(nonMember.Allowed);
        Assert.Equal("target_outside_scope", nonMember.Reason);
    }

    [Fact]
    public async Task HolderGroup_scope_allows_a_colleague_and_refuses_a_stranger()
    {
        var colleague = await Update("user-nodar", "emp-a-eng-1");

        Assert.True(colleague.Allowed);
        Assert.Equal(["grant-a-hr-holder"], colleague.Via);

        var stranger = await Update("user-nodar", "emp-a-finance-1");

        Assert.False(stranger.Allowed);
        Assert.Equal("target_outside_scope", stranger.Reason);
    }

    private Task<DecisionAnswer> Update(string user, string employeeId)
        => _environment.DecideAsync(user, "org-a", "hr", "hr.employee.update", "Person", employeeId);
}
