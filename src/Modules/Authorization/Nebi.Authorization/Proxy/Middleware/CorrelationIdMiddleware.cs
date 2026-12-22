using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nebi.Authorization.Common.Extensions;
using Nebi.Authorization.Configuration;

namespace Nebi.Authorization.Proxy.Middleware;

/// <summary>
/// Establishes the correlation identifier that ties together the proxy log, the authorization
/// decision, the forwarded product request and the audit trail.
/// </summary>
/// <remarks>
/// An inbound identifier is accepted only if it is short and made of safe characters. Writing an
/// arbitrary caller-supplied string into structured logs is a log injection vector, and an
/// unbounded one is also a cheap way to bloat log storage.
/// </remarks>
public sealed class CorrelationIdMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ObservabilityOptions _options;
    private readonly ILogger<CorrelationIdMiddleware> _logger;

    public CorrelationIdMiddleware(
        RequestDelegate next,
        IOptions<ObservabilityOptions> options,
        ILogger<CorrelationIdMiddleware> logger)
    {
        _next = next;
        _options = options.Value;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = ResolveCorrelationId(context);

        var requestContext = context.GetProxyRequestContext();
        requestContext.CorrelationId = correlationId;

        context.Response.Headers[_options.CorrelationIdHeaderName] = correlationId;

        using (_logger.BeginScope(new Dictionary<string, object>
        {
            ["CorrelationId"] = correlationId
        }))
        {
            await _next(context).ConfigureAwait(false);
        }
    }

    private string ResolveCorrelationId(HttpContext context)
    {
        if (_options.AcceptInboundCorrelationId)
        {
            var inbound = context.Request.Headers[_options.CorrelationIdHeaderName];
            if (inbound.Count == 1 && IsAcceptable(inbound[0]))
            {
                return inbound[0]!;
            }
        }

        // The trace identifier is already unique per request and already correlates with the
        // ASP.NET Core view of the same request.
        return context.TraceIdentifier;
    }

    private bool IsAcceptable(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > _options.MaxCorrelationIdLength)
        {
            return false;
        }

        foreach (var character in value)
        {
            var allowed = char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or ':' or '.';
            if (!allowed)
            {
                return false;
            }
        }

        return true;
    }
}
