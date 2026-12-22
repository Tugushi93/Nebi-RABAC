using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Common.Extensions;
using Nebi.Authorization.Configuration;
using Yarp.ReverseProxy.Model;

namespace Nebi.Authorization.Proxy.Middleware;

/// <summary>
/// Turns an unhandled failure on a proxied request into the standardized error contract.
/// </summary>
/// <remarks>
/// <para>
/// This replaces a dedicated middleware that wrapped the proxy pipeline. The application is one
/// host with one <c>UseExceptionHandler</c>, and a second try/catch inside one of its branches
/// was a parallel mechanism for the same job — one that also sat <i>inside</i> the request
/// metrics middleware, so the 500 it wrote was recorded as whatever status the response happened
/// to hold at the time.
/// </para>
/// <para>
/// It handles proxied requests only. Anything else returns <c>false</c> and falls through to the
/// host's problem details, so the Access Management API keeps the error shape it has always had.
/// </para>
/// <para>
/// The caller receives a reason code and nothing else: no exception type, no message, no stack
/// trace, no upstream host name. The detail goes to the log, with the correlation identifier that
/// ties it to the request the caller saw fail.
/// </para>
/// </remarks>
public sealed class ProxyExceptionHandler : IExceptionHandler
{
    private readonly ObservabilityOptions _options;
    private readonly ILogger<ProxyExceptionHandler> _logger;

    public ProxyExceptionHandler(
        IOptions<ObservabilityOptions> options,
        ILogger<ProxyExceptionHandler> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        // Not a proxied request: the host's own handling owns it.
        if (httpContext.Features.Get<IReverseProxyFeature>() is null)
        {
            return false;
        }

        // The caller is gone. There is nobody to write a contract for, and a cancellation is not
        // a proxy fault worth logging as one. Declining here preserves the behaviour of the
        // middleware this replaces, which did not catch on an aborted request.
        if (httpContext.RequestAborted.IsCancellationRequested)
        {
            return false;
        }

        var requestContext = httpContext.GetProxyRequestContext();

        _logger.LogError(
            exception,
            "Unhandled exception while processing {Method} request for product {ProductId}. " +
            "CorrelationId: {CorrelationId}.",
            httpContext.Request.Method,
            requestContext.Product?.ProductId,
            requestContext.CorrelationId);

        if (httpContext.Response.HasStarted)
        {
            // Part of the upstream response is already on the wire. Completing it would imply a
            // success that did not happen, so the connection is cut instead.
            httpContext.Abort();
            return true;
        }

        // UseExceptionHandler clears the response before handlers run, which takes the
        // correlation header with it. Restore it: a 500 is the response a caller most needs to
        // correlate with a log line.
        if (!string.IsNullOrEmpty(requestContext.CorrelationId))
        {
            httpContext.Response.Headers[_options.CorrelationIdHeaderName] = requestContext.CorrelationId;
        }

        await ProblemResponseWriter.WriteAsync(httpContext, ReasonCodes.InternalError).ConfigureAwait(false);

        return true;
    }
}
