
namespace Nebi.Authorization.Proxy.Routing;

/// <summary>
/// A validated product, as it exists after startup validation. Immutable for the lifetime of
/// the process: the proxy uses a startup configuration snapshot and does not reload.
/// </summary>
public sealed record Product
{
    public required string ProductId { get; init; }

    public required string DisplayName { get; init; }

    /// <summary>The authorization strategy. Always explicit: there is no default and no fallback.</summary>
    public required AuthorizationMode AuthorizationMode { get; init; }

    /// <summary>
    /// Disabled products stay in the catalog so their routes resolve to a known, deliberately
    /// rejected product rather than to nothing.
    /// </summary>
    public required bool Enabled { get; init; }

    /// <summary>
    /// The path prefix the product is mounted under in the proxy, for example <c>/hr</c>.
    /// Used to translate a proxy path into the product route space before manifest matching.
    /// </summary>
    public required string PathPrefix { get; init; }
}
