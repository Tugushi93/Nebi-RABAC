using System.Net;
using System.Text;
using Nebi.Api.IntegrationTests.Infrastructure;

namespace Nebi.Api.IntegrationTests.Scenarios;

/// <summary>
/// Directory Group scope driven through the whole chain: HTTP, the manifest, the engine, and the
/// forwarder.
/// </summary>
/// <remarks>
/// The engine tests already pin the evaluation. What these add is that the decision is the one
/// the caller actually experiences: a refusal stops before YARP and the destination product never
/// sees the request, and an allow arrives there.
/// </remarks>
public class DirectoryGroupScopeScenarioTests : IAsyncLifetime
{
    private readonly NebiApiTestEnvironment _environment = new();

    public Task InitializeAsync() => _environment.InitializeAsync();

    public Task DisposeAsync() => _environment.DisposeAsync();

    [Fact]
    public async Task A_unit_scope_forwards_its_own_people_and_refuses_a_child_unit()
    {
        // Rusudan's grant names dg-a-engineering: Engineering's own members only.
        var own = await _environment.Proxy.SendAsync(Update("user-rusudan", "emp-a-eng-1"));

        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Contains("/employees/emp-a-eng-1", _environment.ForwardedPaths);

        _environment.ClearForwarded();

        var child = await _environment.Proxy.SendAsync(Update("user-rusudan", "emp-a-platform-1"));

        Assert.Equal(HttpStatusCode.Forbidden, child.StatusCode);
        Assert.Equal("target_outside_scope", await ReasonCode(child));
        Assert.False(_environment.Forwarded);
    }

    [Fact]
    public async Task A_unit_with_descendants_scope_forwards_the_child_unit()
    {
        // Same scope kind, same permission, different prepared group: the directory expanded the
        // descendants into dg-a-engineering-tree before publishing it.
        var response = await _environment.Proxy.SendAsync(Update("user-vano", "emp-a-platform-1"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("/employees/emp-a-platform-1", _environment.ForwardedPaths);
    }

    [Fact]
    public async Task A_group_scope_forwards_a_member_and_refuses_a_non_member()
    {
        var member = await _environment.Proxy.SendAsync(Update("user-mindia", "emp-a-it-1"));

        Assert.Equal(HttpStatusCode.OK, member.StatusCode);

        _environment.ClearForwarded();

        // Same unit as a member of the leadership circle, but not in the circle.
        var nonMember = await _environment.Proxy.SendAsync(Update("user-mindia", "emp-a-finance-2"));

        Assert.Equal(HttpStatusCode.Forbidden, nonMember.StatusCode);
        Assert.False(_environment.Forwarded);
    }

    [Fact]
    public async Task HolderGroup_scope_forwards_a_colleague_and_refuses_a_stranger()
    {
        var colleague = await _environment.Proxy.SendAsync(Update("user-nodar", "emp-a-eng-1"));

        Assert.Equal(HttpStatusCode.OK, colleague.StatusCode);

        _environment.ClearForwarded();

        var stranger = await _environment.Proxy.SendAsync(Update("user-nodar", "emp-a-finance-1"));

        Assert.Equal(HttpStatusCode.Forbidden, stranger.StatusCode);
        Assert.Equal("target_outside_scope", await ReasonCode(stranger));
        Assert.False(_environment.Forwarded);
    }

    // ---- helpers ---------------------------------------------------------------------------------

    private HttpRequestMessage Update(string user, string employeeId)
        => _environment.ProductRequest(
            HttpMethod.Put,
            "/hr/employees/" + employeeId,
            user,
            content: new StringContent("""{"title":"Changed"}""", Encoding.UTF8, "application/json"));

    private async Task<string?> ReasonCode(HttpResponseMessage response)
        => (await _environment.ReadJsonAsync(response)).GetProperty("reasonCode").GetString();
}
