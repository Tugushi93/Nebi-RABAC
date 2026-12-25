using System.Net;
using System.Net.Http.Json;
using Nebi.Api.IntegrationTests.Infrastructure;

namespace Nebi.Api.IntegrationTests.Scenarios;

/// <summary>
/// The correlation identifier a decision can be found by in a trace.
/// </summary>
/// <remarks>
/// A gateway that already has a correlation identifier sends it in the configured header and
/// expects the same value back, so one request can be followed across the gateway, this
/// service and the logs. One that sends nothing, or something that is not an identifier, gets
/// the trace identifier the host assigned — never an echo of arbitrary input.
/// </remarks>
public class CorrelationIdTests : IAsyncLifetime
{
    private const string Header = "X-Correlation-Id";

    private readonly NebiApiTestEnvironment _environment = new();

    public Task InitializeAsync() => _environment.InitializeAsync();

    public Task DisposeAsync() => _environment.DisposeAsync();

    private static object Question => new { userId = "user-nino", organizationId = "org-a", productId = "crm", permissionKey = "crm.customer.list" };

    [Fact]
    public async Task An_acceptable_inbound_correlation_identifier_is_echoed_in_the_response_header()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/authz/decide") { Content = JsonContent.Create(Question) };
        request.Headers.Add(Header, "gateway-trace_0001:a.b");

        var response = await _environment.Decisions.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("gateway-trace_0001:a.b", Assert.Single(response.Headers.GetValues(Header)));
    }

    [Fact]
    public async Task A_request_without_a_correlation_identifier_is_given_one()
    {
        var response = await _environment.Decisions.PostAsJsonAsync("/authz/decide", Question);

        var assigned = Assert.Single(response.Headers.GetValues(Header));
        Assert.False(string.IsNullOrWhiteSpace(assigned));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("has spaces inside")]
    [InlineData("semi;colon")]
    [InlineData("<script>")]
    [InlineData("tab\there")]
    public async Task An_inbound_value_that_is_not_an_identifier_is_replaced_not_echoed(string presented)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/authz/decide") { Content = JsonContent.Create(Question) };
        request.Headers.TryAddWithoutValidation(Header, presented);

        var response = await _environment.Decisions.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var echoed = Assert.Single(response.Headers.GetValues(Header));
        Assert.NotEqual(presented, echoed);
        Assert.False(string.IsNullOrWhiteSpace(echoed));
    }

    [Fact]
    public async Task An_inbound_value_longer_than_the_limit_is_replaced_not_echoed()
    {
        var presented = new string('a', 129);
        var request = new HttpRequestMessage(HttpMethod.Post, "/authz/decide") { Content = JsonContent.Create(Question) };
        request.Headers.Add(Header, presented);

        var response = await _environment.Decisions.SendAsync(request);

        Assert.NotEqual(presented, Assert.Single(response.Headers.GetValues(Header)));
    }

    [Fact]
    public async Task Two_inbound_values_are_ambiguous_and_neither_is_echoed()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/authz/decide") { Content = JsonContent.Create(Question) };
        request.Headers.Add(Header, "first");
        request.Headers.Add(Header, "second");

        var response = await _environment.Decisions.SendAsync(request);

        var echoed = Assert.Single(response.Headers.GetValues(Header));
        Assert.NotEqual("first", echoed);
        Assert.NotEqual("second", echoed);
    }
}
