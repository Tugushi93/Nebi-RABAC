namespace Nebi.Authorization.Proxy.Routing;

/// <summary>
/// The scope dimension a permission is evaluated over. Declared per endpoint in the
/// Endpoint Permission Manifest and mirrors the central Authorization Service's
/// permission <c>target type</c>.
/// </summary>
public enum ScopeRequirement
{
    /// <summary>Holding the permission is sufficient; no resource target is evaluated.</summary>
    None = 0,

    /// <summary>The request acts on a person; the target person must fall inside the caller's scope.</summary>
    Person = 1,

    /// <summary>The request acts on a brand; the target brand must fall inside the caller's scope.</summary>
    Brand = 2
}
