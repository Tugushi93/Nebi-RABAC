namespace Nebi.Authorization.Proxy.Routing;

/// <summary>
/// The validated manifest of one product: every protected endpoint it exposes through the proxy.
/// </summary>
public sealed class EndpointPermissionManifest
{
    public EndpointPermissionManifest(string productId, string manifestVersion, IReadOnlyList<PermissionManifestEntry> endpoints)
    {
        ProductId = productId;
        ManifestVersion = manifestVersion;
        Endpoints = endpoints;
    }

    public string ProductId { get; }

    /// <summary>
    /// Opaque version published by the product (for example a build number). Logged with startup
    /// validation so a deployment can be traced back to the manifest it ran with.
    /// </summary>
    public string ManifestVersion { get; }

    public IReadOnlyList<PermissionManifestEntry> Endpoints { get; }
}
