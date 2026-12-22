namespace Nebi.Authorization.Configuration;

/// <summary>
/// Correlation identifier settings.
/// </summary>
/// <remarks>
/// The tracing and metrics members are gone with the components that read them. What remains is
/// the correlation identifier, which is not telemetry: it ties one decision to the request a
/// product gateway asked it about, and is echoed back on the response.
/// </remarks>
public sealed class ObservabilityOptions
{
    /// <summary>Header carrying the correlation identifier, read on the way in and echoed on the way out.</summary>
    public string CorrelationIdHeaderName { get; set; } = "X-Correlation-Id";

    /// <summary>
    /// Whether an inbound correlation identifier is accepted. Turn it off at an untrusted edge,
    /// where a caller could otherwise collide identifiers on purpose.
    /// </summary>
    public bool AcceptInboundCorrelationId { get; set; } = true;

    /// <summary>Longest accepted inbound correlation identifier. Longer values are replaced, not truncated.</summary>
    public int MaxCorrelationIdLength { get; set; } = 128;

}
