using Nebi.Authorization.Proxy.Routing;

namespace Nebi.Authorization.Configuration;

/// <summary>
/// One product as written in <c>products.json</c>.
/// </summary>
/// <remarks>
/// <see cref="AuthorizationMode"/> is bound as a string rather than as the enum so that an
/// unrecognised value produces a precise startup error instead of a binder exception or a
/// silently out-of-range enum value. There is no default: an unreadable mode fails startup and
/// never falls back to StandardRbac.
/// </remarks>
public sealed class ProductOptions
{
    public string? ProductId { get; set; }

    public string? DisplayName { get; set; }

    /// <summary>Expected to be <c>StandardRbac</c> or <c>ScopedRbac</c>.</summary>
    public string? AuthorizationMode { get; set; }

    /// <summary>Required. Absent means the operator did not state an intent, which fails startup.</summary>
    public bool? Enabled { get; set; }

    /// <summary>The path prefix the product is mounted under in the proxy, for example <c>/hr</c>.</summary>
    public string? PathPrefix { get; set; }
}
