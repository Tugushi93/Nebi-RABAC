using Microsoft.AspNetCore.Http;
using Nebi.Authorization.Proxy.Middleware;
using Yarp.ReverseProxy.Configuration;
using Yarp.ReverseProxy.Model;

namespace Nebi.Authorization.Common.Extensions;

public static class HttpContextExtensions
{
    /// <summary>
    /// Returns the configuration of the YARP route that matched, or <c>null</c> when no proxy
    /// route matched the request.
    /// </summary>
    /// <remarks>
    /// Inside the proxy pipeline the route is published on <see cref="IReverseProxyFeature"/>.
    /// The endpoint metadata is used as a fallback so the same helper works for middleware
    /// placed at application level, after routing but before the proxy endpoint runs.
    /// </remarks>
    public static RouteConfig? GetMatchedRouteConfig(this HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var proxyFeature = context.Features.Get<IReverseProxyFeature>();
        if (proxyFeature is not null)
        {
            return proxyFeature.Route.Config;
        }

        return context.GetEndpoint()?.Metadata.GetMetadata<RouteModel>()?.Config;
    }

    /// <summary>
    /// Returns the per-request proxy context, creating it on first access.
    /// </summary>
    public static ProxyRequestContext GetProxyRequestContext(this HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var requestContext = context.Features.Get<ProxyRequestContext>();
        if (requestContext is null)
        {
            requestContext = new ProxyRequestContext();
            context.Features.Set(requestContext);
        }

        return requestContext;
    }
}
