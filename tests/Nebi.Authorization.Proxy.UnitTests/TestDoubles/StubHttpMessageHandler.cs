namespace Nebi.Authorization.Proxy.UnitTests.TestDoubles;

/// <summary>
/// A controllable transport for the typed Authorization Service client: returns a prepared
/// response, throws a prepared exception, or stalls, and records what was sent.
/// </summary>
public sealed class StubHttpMessageHandler : HttpMessageHandler
{
    private readonly HttpResponseMessage? _response;
    private readonly Exception? _exception;

    public StubHttpMessageHandler(HttpResponseMessage response) => _response = response;

    public StubHttpMessageHandler(Exception exception) => _exception = exception;

    /// <summary>Held before answering, to exercise the per-decision deadline.</summary>
    public TimeSpan Delay { get; set; } = TimeSpan.Zero;

    public int CallCount { get; private set; }

    public string? LastRequestBody { get; private set; }

    public HttpRequestMessage? LastRequest { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        CallCount++;
        LastRequest = request;

        if (request.Content is not null)
        {
            LastRequestBody = await request.Content.ReadAsStringAsync(cancellationToken);
        }

        if (Delay > TimeSpan.Zero)
        {
            await Task.Delay(Delay, cancellationToken);
        }

        if (_exception is not null)
        {
            throw _exception;
        }

        return _response!;
    }
}
