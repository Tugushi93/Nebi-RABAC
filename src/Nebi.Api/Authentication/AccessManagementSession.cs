namespace Nebi.Api.Authentication;

/// <summary>
/// The application context a JWT names when it was issued for Access Management itself.
/// </summary>
/// <remarks>
/// <para>
/// A token carries <c>sub</c> (who), <c>org</c> (the selected organization) and <c>productId</c>
/// (the selected application context). For a business product the context is that product's
/// identifier and the token is what the product's gateway presents to Authorization. For the
/// administrative application the context is <see cref="ProductId"/>: not a product anybody
/// subscribes to, and distinct from the internal <c>access</c> product that holds the
/// administrative permission keys.
/// </para>
/// <para>
/// The Access Management API accepts only tokens issued for this context. A business product
/// token identifies the same person, but it was issued for a gateway, and presenting it to the
/// administrative API is refused before any operation is considered. The token grants nothing by
/// itself either way: every operation re-checks administrative authority in the configuration.
/// </para>
/// </remarks>
public static class AccessManagementSession
{
    public const string ProductId = "access-management";

    public const string ProductClaim = "productId";

    public const string OrganizationClaim = "org";

    /// <summary>The authorization policy every Access Management controller requires.</summary>
    public const string PolicyName = "AccessManagementSession";
}
