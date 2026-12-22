using System.Net;
using System.Text.Json;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Proxy.IntegrationTests.Infrastructure;

namespace Nebi.Authorization.Proxy.IntegrationTests;

/// <summary>
/// The pipeline properties the consolidation had to keep, and the two it had to fix.
/// </summary>
/// <remarks>
/// These are about the shape of a failure rather than about who may do what: the challenge on a
/// 401, the correlation header on an error, the contract an unhandled exception produces, and the
/// status that failure is counted under. Each of them is invisible to the authorization tests,
/// which assert status codes and reason codes and would pass either way.
/// </remarks>
public class PipelineCorrectnessTests : IAsyncLifetime
{
    private readonly ProxyTestFixture _fixture = new();

    public Task InitializeAsync() => _fixture.InitializeAsync();

    public Task DisposeAsync() => _fixture.DisposeAsync();

    // ---- 401 carries a challenge -----------------------------------------------------------

    [Fact]
    public async Task An_unauthenticated_request_is_challenged_with_the_bearer_scheme()
    {
        var response = await _fixture.Client.SendAsync(
            ProxyTestFixture.Request(HttpMethod.Get, "/hr/employees", user: null));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        // RFC 9110 requires it, and without it a client cannot tell which credential to present.
        var challenge = Assert.Single(response.Headers.WwwAuthenticate);
        Assert.Equal("Bearer", challenge.Scheme);
        Assert.Null(challenge.Parameter);
    }

    [Fact]
    public async Task A_refusal_that_is_not_an_authentication_failure_carries_no_challenge()
    {
        _fixture.Authorization.AlwaysDeny();

        var response = await _fixture.Client.SendAsync(
            ProxyTestFixture.Request(HttpMethod.Get, "/hr/employees"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(response.Headers.WwwAuthenticate);
    }

    // ---- the correlation header survives an error ------------------------------------------

    [Fact]
    public async Task An_error_response_carries_the_correlation_header_and_not_only_the_body()
    {
        // The writer used to call Response.Clear(), which dropped every header set so far. The
        // body kept the identifier; the header a caller reads without parsing JSON did not.
        _fixture.Authorization.AlwaysDeny();

        var request = ProxyTestFixture.Request(HttpMethod.Get, "/hr/employees");
        request.Headers.Add("X-Correlation-Id", "trace-this-failure");

        var response = await _fixture.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        Assert.True(
            response.Headers.TryGetValues("X-Correlation-Id", out var header),
            "the error response carried no correlation header");

        Assert.Equal("trace-this-failure", Assert.Single(header!));

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("trace-this-failure", document.RootElement.GetProperty("correlationId").GetString());
    }

    [Theory]
    [InlineData("/hr/employees")]
    [InlineData("/hr/unmapped-endpoint")]
    public async Task So_does_every_other_refusal(string path)
    {
        _fixture.Authorization.AlwaysDeny();

        var request = ProxyTestFixture.Request(HttpMethod.Get, path);
        request.Headers.Add("X-Correlation-Id", "trace-all-refusals");

        var response = await _fixture.Client.SendAsync(request);

        Assert.False(response.IsSuccessStatusCode);
        Assert.Equal("trace-all-refusals", Assert.Single(response.Headers.GetValues("X-Correlation-Id")));
    }

    // ---- unmatched routes ---------------------------------------------------------------------

    [Fact]
    public async Task An_unmatched_route_still_answers_the_proxy_error_contract()
    {
        var response = await _fixture.Client.GetAsync("/nothing-is-mounted-here");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(ReasonCodes.RouteNotFound, document.RootElement.GetProperty("reasonCode").GetString());
    }

    [Fact]
    public async Task The_fallback_does_not_shadow_a_mapped_endpoint()
    {
        // The 404 contract is a fallback endpoint now. A fallback matches only when nothing else
        // did, so the endpoints the host maps must still answer for themselves.
        var live = await _fixture.Client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, live.StatusCode);

        var ready = await _fixture.Client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);

        // An Access Management route exists and enforces its own rules: it answers 401/403, which
        // is a route answering, not a route that was never found.
        var accessManagement = await _fixture.Client.PostAsync(
            "/api/access-management/organizations/list",
            content: null);

        Assert.NotEqual(HttpStatusCode.NotFound, accessManagement.StatusCode);
    }

    [Fact]
    public async Task The_fallback_is_not_a_path_to_a_product()
    {

        var response = await _fixture.Client.SendAsync(
            ProxyTestFixture.Request(HttpMethod.Get, "/not-a-product/employees"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.False(_fixture.Upstream.WasCalled);
    }
}
