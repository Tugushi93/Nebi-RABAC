using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nebi.Authorization.Configuration;

namespace Nebi.Authorization.Proxy.Middleware;

/// <summary>
/// Removes identity headers a client supplied, before anything else in the pipeline can read them.
/// </summary>
/// <remarks>
/// <para>
/// The proxy adds headers such as <c>X-Nebi-User-Id</c> to the forwarded request. If a caller
/// could set those headers itself, a product that trusts them would accept a forged identity, and
/// the proxy would be the thing that made the forgery look legitimate. Stripping them on the way
/// in means the only source of those values is the proxy, after a decision.
/// </para>
/// <para>
/// This runs before routing and before authentication, so no later stage can observe the
/// client-supplied values even by accident.
/// </para>
/// </remarks>
public sealed class InboundHeaderSanitizerMiddleware
{
    private readonly RequestDelegate _next;
    private readonly string[] _untrustedHeaders;
    private readonly ILogger<InboundHeaderSanitizerMiddleware> _logger;

    public InboundHeaderSanitizerMiddleware(
        RequestDelegate next,
        IOptions<ForwardingOptions> options,
        ILogger<InboundHeaderSanitizerMiddleware> logger)
    {
        _next = next;
        _untrustedHeaders = [.. options.Value.UntrustedInboundHeaders];
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        foreach (var header in _untrustedHeaders)
        {
            if (context.Request.Headers.Remove(header))
            {
                // Logged at debug: an occurrence is usually a misconfigured client rather than an
                // attack, and at warning level a hostile caller could flood the logs at will.
                _logger.LogDebug("Stripped untrusted inbound header {HeaderName} from the request.", header);
            }
        }

        await _next(context).ConfigureAwait(false);
    }
}
