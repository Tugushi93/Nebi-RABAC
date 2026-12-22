using Nebi.Authorization.Proxy.Routing;
using Microsoft.Extensions.Options;
using Nebi.Authorization.Common.Extensions;
using Nebi.Authorization.Configuration;
using Yarp.ReverseProxy.Transforms.Builder;
using Yarp.ReverseProxy.Transforms;

namespace Nebi.Authorization.Proxy.Forwarding;

/// <summary>
/// Header names the proxy sets on the forwarded request. The same names are stripped on the way
/// in, so a value on a forwarded request can only have come from the proxy.
/// </summary>
public static class NebiForwardedHeaders
{
    public const string UserId = "X-Nebi-User-Id";
    public const string OrganizationId = "X-Nebi-Organization-Id";
    public const string ProductId = "X-Nebi-Product-Id";
    public const string PermissionKey = "X-Nebi-Permission-Key";
    public const string AuthorizationMode = "X-Nebi-Authorization-Mode";
    public const string CorrelationId = "X-Correlation-Id";
}

/// <summary>
/// Adds the decided authorization context to the forwarded request.
/// </summary>
/// <remarks>
/// <para>
/// This transform runs only on the forwarding path, which is only reached after an Allowed
/// decision. The headers are context, not a verdict: a product must still sit behind a protected
/// ingress that accepts connections from the proxy only, and must authenticate the proxy as a
/// peer. Trust that rests on a header alone is trust in whoever can open a socket to the product.
/// </para>
/// <para>
/// Forwarding is done by YARP: the method, body, query string and headers are preserved by the
/// configured route transforms. The proxy never rewrites a request into a redirect, because a
/// redirect would hand the caller a URL that bypasses this gate.
/// </para>
/// </remarks>
public sealed class IdentityForwardingTransformProvider : ITransformProvider
{
    private readonly ForwardingOptions _options;

    public IdentityForwardingTransformProvider(IOptions<ForwardingOptions> options)
    {
        _options = options.Value;
    }

    public void ValidateRoute(TransformRouteValidationContext context)
    {
    }

    public void ValidateCluster(TransformClusterValidationContext context)
    {
    }

    public void Apply(TransformBuilderContext context)
    {
        context.AddRequestTransform(transformContext =>
        {
            var requestContext = transformContext.HttpContext.GetProxyRequestContext();

            // Removed unconditionally, even when adding is disabled: a header that reached this
            // point without the proxy setting it must not continue to the product.
            foreach (var header in _options.UntrustedInboundHeaders)
            {
                transformContext.ProxyRequest.Headers.Remove(header);
            }

            if (!_options.AddIdentityHeaders)
            {
                return ValueTask.CompletedTask;
            }

            Set(transformContext, NebiForwardedHeaders.UserId, requestContext.UserId);
            Set(transformContext, NebiForwardedHeaders.OrganizationId, requestContext.OrganizationId);
            Set(transformContext, NebiForwardedHeaders.ProductId, requestContext.Product?.ProductId);
            Set(transformContext, NebiForwardedHeaders.PermissionKey, requestContext.Permission?.Entry.PermissionKey);
            Set(
                transformContext,
                NebiForwardedHeaders.AuthorizationMode,
                requestContext.Product?.AuthorizationMode.ToString());
            Set(transformContext, NebiForwardedHeaders.CorrelationId, requestContext.CorrelationId);

            return ValueTask.CompletedTask;
        });
    }

    private static void Set(RequestTransformContext context, string name, string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return;
        }

        context.ProxyRequest.Headers.Remove(name);
        context.ProxyRequest.Headers.TryAddWithoutValidation(name, value);
    }
}
