using System.Net;
using System.Text.Json;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Proxy.IntegrationTests.Infrastructure;

namespace Nebi.Authorization.Proxy.IntegrationTests;

/// <summary>
/// What happens when something inside the proxy pipeline throws.
/// </summary>
/// <remarks>
/// The caller must receive the proxy error contract with <c>internal_error</c> and nothing about
/// the exception itself, the correlation header must survive the response being cleared, and the
/// request must never reach the destination product.
/// </remarks>
public class UnhandledFailureTests : IAsyncLifetime
{
    private readonly FailingPipelineFixture _fixture = new();

    public Task InitializeAsync() => _fixture.InitializeAsync();

    public Task DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task An_unexpected_failure_answers_the_proxy_error_contract()
    {
        _fixture.Resolver.ShouldThrow = true;

        var response = await _fixture.Client.SendAsync(
            ProxyTestFixture.Request(HttpMethod.Get, "/hr/employees"));

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(ReasonCodes.InternalError, document.RootElement.GetProperty("reasonCode").GetString());
        Assert.Equal(500, document.RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task An_unexpected_failure_exposes_nothing_about_itself()
    {
        _fixture.Resolver.ShouldThrow = true;

        var response = await _fixture.Client.SendAsync(
            ProxyTestFixture.Request(HttpMethod.Get, "/hr/employees"));

        var body = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain("SECRET-UPSTREAM-DETAIL", body, StringComparison.Ordinal);
        Assert.DoesNotContain("InvalidOperationException", body, StringComparison.Ordinal);
        Assert.DoesNotContain("   at ", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Simulated failure", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unexpected_failure_still_carries_the_correlation_header()
    {
        // UseExceptionHandler clears the response before a handler runs, which takes the header
        // with it. A 500 is the response most worth correlating with a log line, so the handler
        // puts it back.
        _fixture.Resolver.ShouldThrow = true;

        var request = ProxyTestFixture.Request(HttpMethod.Get, "/hr/employees");
        request.Headers.Add("X-Correlation-Id", "trace-the-failure");

        var response = await _fixture.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("trace-the-failure", Assert.Single(response.Headers.GetValues("X-Correlation-Id")));

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("trace-the-failure", document.RootElement.GetProperty("correlationId").GetString());
    }

    [Fact]
    public async Task An_unexpected_failure_never_reaches_the_product()
    {
        _fixture.Resolver.ShouldThrow = true;

        var response = await _fixture.Client.SendAsync(
            ProxyTestFixture.Request(HttpMethod.Get, "/hr/employees"));

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.False(_fixture.Upstream.WasCalled);
    }

}
