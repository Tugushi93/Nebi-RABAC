using Nebi.Authorization.Proxy.Routing;
using Microsoft.AspNetCore.Http;

namespace Nebi.Authorization.Proxy.Resolvers;

/// <summary>
/// Resolves the permission required by an incoming request from the manifest of the product
/// the matched route belongs to.
/// </summary>
public interface IPermissionResolver
{
    PermissionResolutionResult Resolve(Product product, HttpContext context);
}
