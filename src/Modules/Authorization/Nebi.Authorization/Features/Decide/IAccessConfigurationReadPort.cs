namespace Nebi.Authorization.Features.Decide;

/// <summary>
/// How the Authorization module reads access configuration.
/// </summary>
/// <remarks>
/// <para>
/// The module defines this port; it does not know who implements it. In this phase the
/// implementation adapts the AccessManagement public read contract in process. When the two
/// modules separate, only the adapter changes.
/// </para>
/// <para>
/// There are no writes. Authorization evaluates configuration and never modifies it.
/// </para>
/// </remarks>
public interface IAccessConfigurationReadPort
{
    /// <summary>
    /// Takes one consistent view of the access configuration.
    /// </summary>
    /// <remarks>
    /// A decision calls this once and answers every question against the returned snapshot, so a
    /// concurrent administrative change cannot show a half-applied state: a decision either sees
    /// the configuration before a commit or the configuration after it, never a mixture.
    /// </remarks>
    IAccessConfigurationSnapshot GetSnapshot();
}

/// <summary>One immutable view of the access configuration.</summary>
public interface IAccessConfigurationSnapshot
{
    AuthorizationUser? FindUser(string userId);

    AuthorizationOrganization? FindOrganization(string organizationId);

    /// <summary>True only for a membership row that exists and is active.</summary>
    bool IsActiveMember(string userId, string organizationId);

    AuthorizationProduct? FindProduct(string productId);

    AuthorizationPermission? FindPermission(string permissionKey);

    /// <summary>
    /// Every grant the user holds in exactly this organization and product.
    /// </summary>
    /// <remarks>
    /// The context is part of the query rather than a filter applied afterwards. A grant from
    /// another organization or product is never returned, so it cannot be used by accident.
    /// </remarks>
    IReadOnlyList<AuthorizationGrant> GetGrants(string userId, string organizationId, string productId);

    AuthorizationEmployee? FindEmployee(string employeeId);

    /// <summary>
    /// True when the directory publishes this employee as a member of this group.
    /// </summary>
    /// <remarks>
    /// The whole of what the engine asks about organizational structure. Whether the named group
    /// means one unit or a unit and everything beneath it was decided by the directory when it
    /// prepared the group; the engine cannot tell the two apart and does not need to.
    /// </remarks>
    bool IsDirectoryGroupMember(string directoryGroupId, string employeeId);

    AuthorizationBrand? FindBrand(string brandId);

    /// <summary>
    /// True when the product is both globally active and enabled for this organization.
    /// </summary>
    /// <remarks>
    /// Registering a product in the catalog does not make it available to anybody. Availability
    /// is per organization, and a complete RBAC chain in a product the organization was never
    /// given must still be refused.
    /// </remarks>
    bool IsProductEnabledForOrganization(string organizationId, string productId);
}
