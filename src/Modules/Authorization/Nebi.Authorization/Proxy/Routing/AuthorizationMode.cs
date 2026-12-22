namespace Nebi.Authorization.Proxy.Routing;

/// <summary>
/// The authorization strategy a product is evaluated with. Configured per product in
/// <c>products.json</c> and never inferred at request time.
/// </summary>
public enum AuthorizationMode
{
    /// <summary>User -&gt; Group -&gt; Role -&gt; Permission, evaluated for a product and an organization.</summary>
    StandardRbac = 1,

    /// <summary>
    /// User -&gt; Group -&gt; Role -&gt; Permission + Scope. Adds a resource-level scope check for
    /// permissions whose manifest entry declares a scope requirement.
    /// </summary>
    ScopedRbac = 2
}
