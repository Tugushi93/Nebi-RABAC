using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.Proxy.Routing;


namespace Nebi.Authorization.Proxy;

/// <summary>
/// Everything the handler needs: the context built by the authorization middleware, the manifest
/// entry that matched, the route values captured by that entry, and the authorization capability
/// the product declares.
/// </summary>
public sealed record AuthorizationRequest
{
    /// <summary>The context built from the authenticated identity, product and organization.</summary>
    public required AuthorizationContext Context { get; init; }

    /// <summary>The permission manifest entry that matched the request method and path.</summary>
    public required PermissionManifestEntry Permission { get; init; }

    /// <summary>
    /// The authorization capability the product declares in <c>products.json</c>. It describes
    /// what the product supports; it does not select an implementation. Whether a given request
    /// is scope-evaluated is decided by <see cref="PermissionManifestEntry.ScopeRequirement"/>.
    /// </summary>
    public required AuthorizationMode ProductAuthorizationMode { get; init; }

    /// <summary>
    /// Route values captured by the manifest route pattern. This is the only request-derived source
    /// of resource identifiers in this phase: no body parsing, no reflection.
    /// </summary>
    public required IReadOnlyDictionary<string, string?> RouteValues { get; init; }
}
