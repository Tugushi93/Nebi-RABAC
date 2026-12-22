using Microsoft.AspNetCore.Http;

namespace Nebi.Authorization.Proxy.Resolvers;

/// <summary>
/// Resolves the product for a request from trusted server-side route metadata.
/// </summary>
public interface IProductResolver
{
    ProductResolutionResult Resolve(HttpContext context);
}
