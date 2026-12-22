using Nebi.Authorization.Proxy.Routing;

namespace Nebi.Authorization.Configuration;

/// <summary>
/// The <c>PermissionManifests</c> section of <c>permissions.json</c>: the proxy-side shape of the
/// Endpoint Permission Manifest contract, keyed by product identifier.
/// </summary>
public sealed class PermissionManifestOptions
{
    public Dictionary<string, ProductManifestOptions> PermissionManifests { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>One product manifest as published by that product.</summary>
public sealed class ProductManifestOptions
{
    public string? ProductId { get; set; }

    /// <summary>Opaque version stamped by the publishing product, logged at startup.</summary>
    public string? ManifestVersion { get; set; }

    public List<EndpointPermissionOptions> Endpoints { get; set; } = [];
}

/// <summary>One protected endpoint declaration.</summary>
public sealed class EndpointPermissionOptions
{
    /// <summary>The HTTP method. Explicit; wildcards are not supported.</summary>
    public string? Method { get; set; }

    /// <summary>The product-local route pattern, excluding the proxy path prefix.</summary>
    public string? RoutePattern { get; set; }

    /// <summary>The stable permission key declared on the product endpoint.</summary>
    public string? PermissionKey { get; set; }

    /// <summary>Expected to be <c>None</c>, <c>Person</c> or <c>Brand</c>.</summary>
    public string? ScopeRequirement { get; set; }

    public ResourceTargetOptions? ResourceTarget { get; set; }
}

/// <summary>Where the resource acted on is found. Phase 1 supports <c>Route</c> only.</summary>
public sealed class ResourceTargetOptions
{
    public string? ResourceType { get; set; }

    public string? Source { get; set; }

    /// <summary>The route parameter name holding the identifier.</summary>
    public string? Key { get; set; }
}
