namespace Nebi.Authorization.Proxy.Routing;

/// <summary>
/// One manifest entry matched against one request, with the route values that matching produced.
/// </summary>
/// <remarks>
/// The route values are carried here rather than read from the request later because the match is
/// what produced them: the manifest's route pattern is what names <c>{employeeId}</c>, and it is
/// the same match that says the permission needs that value as its scope target. Reading them
/// apart would let the two disagree.
/// </remarks>
public sealed record PermissionMatch
{
    /// <summary>The manifest entry whose method and route pattern matched.</summary>
    public required PermissionManifestEntry Entry { get; init; }

    /// <summary>Route values captured by the entry's pattern, keyed by parameter name.</summary>
    public required IReadOnlyDictionary<string, string?> RouteValues { get; init; }
}
