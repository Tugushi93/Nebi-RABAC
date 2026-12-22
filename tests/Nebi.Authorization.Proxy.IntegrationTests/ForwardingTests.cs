using System.Net;
using System.Text;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Proxy.IntegrationTests.Infrastructure;

namespace Nebi.Authorization.Proxy.IntegrationTests;

/// <summary>
/// What happens to a request once it has been allowed.
/// </summary>
public class ForwardingTests : IAsyncLifetime
{
    private readonly ProxyTestFixture _fixture = new();

    public Task InitializeAsync() => _fixture.InitializeAsync();

    public Task DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task An_allowed_request_reaches_the_destination_product()
    {
        var response = await _fixture.Client.SendAsync(
            ProxyTestFixture.Request(HttpMethod.Get, "/hr/employees"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(_fixture.Upstream.WasCalled);
        Assert.Equal("/employees", _fixture.Upstream.LastRequest!.Path);
    }

    [Fact]
    public async Task The_upstream_response_is_returned_to_the_caller()
    {
        var response = await _fixture.Client.SendAsync(
            ProxyTestFixture.Request(HttpMethod.Get, "/hr/employees"));

        Assert.Equal("upstream:/employees", await response.Content.ReadAsStringAsync());
        Assert.Equal("true", response.Headers.GetValues("X-Upstream-Handled").Single());
    }

    [Fact]
    public async Task The_original_method_body_and_query_string_are_preserved()
    {
        const string body = """{"reason":"annual leave","days":3}""";

        var request = ProxyTestFixture.Request(
            HttpMethod.Post,
            "/hr/employees/4711/vacations/99/approve?notify=true&locale=ka-GE",
            content: new StringContent(body, Encoding.UTF8, "application/json"));

        var response = await _fixture.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var forwarded = _fixture.Upstream.LastRequest!;
        Assert.Equal("POST", forwarded.Method);
        Assert.Equal("/employees/4711/vacations/99/approve", forwarded.Path);
        Assert.Equal("?notify=true&locale=ka-GE", forwarded.QueryString);
        Assert.Equal(body, forwarded.Body);
        Assert.StartsWith("application/json", forwarded.Header("Content-Type"));
    }

    [Fact]
    public async Task Forwarding_is_not_a_redirect()
    {
        // A redirect would hand the caller a URL that reaches the product without passing the
        // gate, so any 3xx here is a failure of the whole design.
        var response = await _fixture.Client.SendAsync(
            ProxyTestFixture.Request(HttpMethod.Get, "/hr/employees"));

        Assert.NotEqual(HttpStatusCode.Redirect, response.StatusCode);
        Assert.False(response.Headers.Contains("Location"));
        Assert.True((int)response.StatusCode < 300);
    }

    [Fact]
    public async Task The_decided_identity_is_added_to_the_forwarded_request()
    {
        await _fixture.Client.SendAsync(
            ProxyTestFixture.Request(HttpMethod.Get, "/hr/employees", user: "nino", organizations: "upgaming", selectedOrganization: "upgaming"));

        var forwarded = _fixture.Upstream.LastRequest!;
        Assert.Equal("nino", forwarded.Header("X-Nebi-User-Id"));
        Assert.Equal("upgaming", forwarded.Header("X-Nebi-Organization-Id"));
        Assert.Equal("hr", forwarded.Header("X-Nebi-Product-Id"));
        Assert.Equal("hr.employee.list", forwarded.Header("X-Nebi-Permission-Key"));
        Assert.Equal("ScopedRbac", forwarded.Header("X-Nebi-Authorization-Mode"));
    }

    [Fact]
    public async Task Untrusted_identity_headers_supplied_by_the_caller_are_stripped()
    {
        var request = ProxyTestFixture.Request(HttpMethod.Get, "/hr/employees", user: "nino", organizations: "org-a", selectedOrganization: "org-a");
        request.Headers.Add("X-Nebi-User-Id", "attacker");
        request.Headers.Add("X-Nebi-Product-Id", "crm");
        request.Headers.Add("X-Nebi-Permission-Key", "hr.everything.do");

        var response = await _fixture.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var forwarded = _fixture.Upstream.LastRequest!;
        Assert.Equal("nino", forwarded.Header("X-Nebi-User-Id"));
        Assert.Equal("hr", forwarded.Header("X-Nebi-Product-Id"));
        Assert.Equal("hr.employee.list", forwarded.Header("X-Nebi-Permission-Key"));
    }

    [Fact]
    public async Task A_forged_identity_header_does_not_become_the_authorization_subject()
    {
        var request = ProxyTestFixture.Request(HttpMethod.Get, "/hr/employees", user: "nino");
        request.Headers.Add("X-Nebi-User-Id", "attacker");

        await _fixture.Client.SendAsync(request);

        Assert.Equal("nino", _fixture.Authorization.LastContext!.UserId);
    }

    [Fact]
    public async Task A_correlation_identifier_is_returned_and_forwarded()
    {
        var request = ProxyTestFixture.Request(HttpMethod.Get, "/hr/employees");
        request.Headers.Add("X-Correlation-Id", "correlation-under-test");

        var response = await _fixture.Client.SendAsync(request);

        Assert.Equal("correlation-under-test", response.Headers.GetValues("X-Correlation-Id").Single());
        Assert.Equal("correlation-under-test", _fixture.Upstream.LastRequest!.Header("X-Correlation-Id"));
        Assert.Equal("correlation-under-test", _fixture.Authorization.LastContext!.CorrelationId);
    }

    [Fact]
    public async Task A_route_marked_public_is_forwarded_without_an_identity()
    {
        var response = await _fixture.Client.GetAsync("/crm/public/ping");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(_fixture.Upstream.WasCalled);
        Assert.Equal(0, _fixture.Authorization.CallCount);
    }

    [Fact]
    public async Task A_request_matching_no_route_is_answered_with_the_error_contract()
    {
        var response = await _fixture.Client.SendAsync(
            ProxyTestFixture.Request(HttpMethod.Get, "/nothing-here"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains(ReasonCodes.RouteNotFound, await response.Content.ReadAsStringAsync());
        Assert.False(_fixture.Upstream.WasCalled);
    }
}
