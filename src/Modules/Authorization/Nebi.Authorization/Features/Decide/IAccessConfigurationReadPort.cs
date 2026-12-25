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

    /// <summary>
    /// The membership row, active or not; null when the user has none here.
    /// </summary>
    /// <remarks>
    /// Reporting only. A decision asks <see cref="IsActiveMember"/>, which is the question it
    /// actually has; this distinguishes "membership switched off" from "never a member" for an
    /// administrator reading a summary.
    /// </remarks>
    AuthorizationMembership? FindMembership(string userId, string organizationId);

    AuthorizationProduct? FindProduct(string productId);

    AuthorizationPermission? FindPermission(string permissionKey);

    /// <summary>
    /// Every assignment the user holds in exactly this organization and product.
    /// </summary>
    /// <remarks>
    /// The context is part of the query rather than a filter applied afterwards. A assignment from
    /// another organization or product is never returned, so it cannot be used by accident.
    /// </remarks>
    IReadOnlyList<AuthorizationAssignment> GetAssignments(string userId, string organizationId, string productId);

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
    /// True when the brand belongs to the organization, is active, and is enabled for the product
    /// there. The engine asks this for every Brand target before any scope row is read.
    /// </summary>
    bool IsBrandAvailable(string organizationId, string productId, string brandId);

    /// <summary>The identifiers of every brand currently available in one product of one organization, in a fixed order.</summary>
    IReadOnlyList<string> GetAvailableBrandIds(string organizationId, string productId);

    /// <summary>The employee records of one organization linked to one user: what <see cref="ScopeKind.Self"/> resolves to.</summary>
    IReadOnlyList<AuthorizationEmployee> FindEmployeesOfUser(string userId, string organizationId);

    /// <summary>
    /// True when the product is both globally active and enabled for this organization.
    /// </summary>
    /// <remarks>
    /// Registering a product in the catalog does not make it available to anybody. Availability
    /// is per organization, and a complete RBAC chain in a product the organization was never
    /// given must still be refused.
    /// </remarks>
    bool IsProductEnabledForOrganization(string organizationId, string productId);

    /// <summary>
    /// True when the organization's subscription row for this product exists and is active,
    /// <b>regardless of the product's own global status</b>.
    /// </summary>
    /// <remarks>
    /// <see cref="IsProductEnabledForOrganization"/> deliberately conflates the two halves,
    /// because a decision needs them conflated: either one being off is a refusal. An
    /// administrator needs them apart, so that a globally retired product and a subscription
    /// that was never granted are not reported as the same thing.
    /// </remarks>
    bool IsProductSubscribed(string organizationId, string productId);

    /// <summary>The Directory Group with this identifier, with the organization that owns it, or <c>null</c>.</summary>
    /// <remarks>
    /// Used to tell a scope row that names a real group from one that names nothing, and to tell
    /// a group of this organization from a group of another. A row pointing at nothing puts no
    /// target in reach and must never read as unrestricted access; a row pointing at another
    /// organization's group is refused by the store, and refused again here should it ever arrive.
    /// </remarks>
    AuthorizationDirectoryGroup? FindDirectoryGroup(string directoryGroupId);
}
