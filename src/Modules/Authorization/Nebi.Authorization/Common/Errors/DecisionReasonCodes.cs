namespace Nebi.Authorization.Common.Errors;

/// <summary>
/// The reason codes the decision endpoint returns.
/// </summary>
/// <remarks>
/// <para>
/// The codes marked <c>package</c> come from the central authorization developer package
/// (authz_developer_package_12.8.2026, section 5.2) and are used with the meaning defined there.
/// </para>
/// <para>
/// The codes marked <c>proposed</c> do not exist in the package yet. The package rejects an
/// unknown or disabled user before its engine runs, as a 401 from the identity layer, so it never
/// needed a reason for it. Here the caller is the proxy, which has already authenticated the
/// user; a transport error would be read as a dependency failure and answered with 503, which is
/// wrong for what is in fact a definite "no". They are therefore returned as ordinary denials and
/// listed in the README as a proposed contract addition.
/// </para>
/// </remarks>
public static class DecisionReasonCodes
{
    /// <summary>Granted.</summary>
    public const string Allowed = "allowed";

    // ---- package ---------------------------------------------------------------------------

    /// <summary>The permission key is not in the catalog, or is no longer active.</summary>
    public const string UnknownPermission = "unknown_permission";

    /// <summary>No assignment of the caller, in this organization and product, carries the permission.</summary>
    public const string NoGrant = "no_grant";

    /// <summary>A scope-bearing permission was requested without a resolvable target.</summary>
    public const string TargetMissing = "target_missing";

    /// <summary>The assignments that carry the permission have no scope row of the required dimension.</summary>
    public const string NoScopeRow = "no_scope_row";

    /// <summary>Scope rows exist, but none of them reaches the requested target.</summary>
    public const string TargetOutsideScope = "target_outside_scope";

    // ---- proposed --------------------------------------------------------------------------

    /// <summary>No user with this identifier exists.</summary>
    public const string UnknownUser = "unknown_user";

    /// <summary>The user exists but is disabled. Holding assignments does not matter.</summary>
    public const string UserDisabled = "user_disabled";

    /// <summary>No organization with this identifier exists.</summary>
    public const string UnknownOrganization = "unknown_organization";

    /// <summary>The organization exists but is disabled.</summary>
    public const string OrganizationDisabled = "organization_disabled";

    /// <summary>
    /// The user has no active membership of the organization. Selecting an organization is not
    /// the same as belonging to it.
    /// </summary>
    public const string OrganizationNotAMember = "organization_not_a_member";

    /// <summary>No product with this identifier exists.</summary>
    public const string UnknownProduct = "unknown_product";

    /// <summary>The product exists but is disabled platform-wide.</summary>
    public const string ProductInactive = "product_inactive";

    /// <summary>
    /// The product is active, but it is not enabled for the organization the request named.
    /// </summary>
    /// <remarks>
    /// Distinct from <see cref="ProductInactive"/> and from <see cref="NoGrant"/> on purpose. The
    /// product is healthy and the user may well hold a complete assignment in it; what is missing is
    /// the organization's subscription, which only a platform administrator can restore. A
    /// gateway operator needs to tell those three apart.
    /// </remarks>
    public const string ProductNotEnabledForOrganization = "product_not_enabled_for_organization";

    /// <summary>The permission exists, but belongs to a different product than the one asked about.</summary>
    public const string PermissionProductMismatch = "permission_product_mismatch";

    /// <summary>
    /// The target exists and belongs to the organization, but is not currently available in this
    /// product: a brand that is disabled, or one the product was never given in this organization.
    /// </summary>
    /// <remarks>
    /// Distinct from <see cref="TargetMissing"/> (nothing by that identifier) and from
    /// <see cref="TargetOutsideScope"/> (reachable in principle, not by this caller's rows): the
    /// remedy is a platform operation on the brand, not a scope change. Applies to the Brand
    /// dimension; an employee record carries no status.
    /// </remarks>
    public const string TargetUnavailable = "target_unavailable";
}
