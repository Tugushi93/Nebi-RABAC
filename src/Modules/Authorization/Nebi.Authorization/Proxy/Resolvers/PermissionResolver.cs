using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Proxy.Routing;
using Microsoft.AspNetCore.Http;

namespace Nebi.Authorization.Proxy.Resolvers;

/// <inheritdoc />
public sealed class PermissionResolver : IPermissionResolver
{
    private readonly PermissionManifest _manifest;

    public PermissionResolver(PermissionManifest manifest)
    {
        _manifest = manifest;
    }

    public PermissionResolutionResult Resolve(Product product, HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(product);
        ArgumentNullException.ThrowIfNull(context);

        if (!_manifest.ContainsProduct(product.ProductId))
        {
            return PermissionResolutionResult.Failed(ReasonCodes.PermissionManifestMissing);
        }

        // The manifest is written in the product route space, so the proxy mount prefix is
        // removed before matching. Startup validation guarantees every YARP route of the
        // product sits under this prefix.
        if (!TryGetProductLocalPath(product, context.Request.Path, out var productLocalPath))
        {
            return PermissionResolutionResult.Failed(ReasonCodes.PermissionMetadataMissing);
        }

        if (!_manifest.TryMatch(product.ProductId, context.Request.Method, productLocalPath, out var match))
        {
            // A route YARP matched but the manifest does not describe is a protected route with
            // no permission metadata. Fail closed: it is never forwarded.
            return PermissionResolutionResult.Failed(ReasonCodes.PermissionMetadataMissing);
        }

        return PermissionResolutionResult.Resolved(match);
    }

    private static bool TryGetProductLocalPath(Product product, PathString requestPath, out PathString productLocalPath)
    {
        if (string.IsNullOrEmpty(product.PathPrefix) || product.PathPrefix == "/")
        {
            productLocalPath = requestPath;
            return true;
        }

        if (requestPath.StartsWithSegments(product.PathPrefix, StringComparison.OrdinalIgnoreCase, out var remaining))
        {
            productLocalPath = remaining.HasValue ? remaining : new PathString("/");
            return true;
        }

        productLocalPath = default;
        return false;
    }
}
