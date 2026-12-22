using Nebi.Authorization.Proxy.Routing;

namespace Nebi.Authorization.Features.Decide;

/// <summary>
/// The read model the evaluation works over.
/// </summary>
/// <remarks>
/// <para>
/// These types belong to the Authorization module, not to AccessManagement. The module defines
/// the shape it needs and an adapter in Authorization.Infrastructure maps the AccessManagement
/// public read contract onto it. That is what keeps this assembly free of any reference to the
/// module that owns the data, so the engine stays movable to its own service later.
/// </para>
/// <para>
/// Everything here is immutable. The Authorization module reads access configuration and never
/// writes it.
/// </para>
/// </remarks>
public enum EntityStatus
{
    Active = 1,
    Disabled = 2
}

/// <summary>The dimension a permission is evaluated over, matching the proxy's ScopeRequirement.</summary>
public enum ScopeDimension
{
    None = 0,
    Person = 1,
    Brand = 2
}

/// <summary>How one scope row decides whether a target is in reach.</summary>
public enum ScopeKind
{
    /// <summary>One named employee.</summary>
    Person = 1,

    /// <summary>Every employee in one named Directory Group, as the directory prepared it.</summary>
    DirectoryGroup = 2,

    /// <summary>Every employee of the organization the grant belongs to.</summary>
    EveryoneInOrganization = 3,

    /// <summary>The employee record of the caller.</summary>
    Self = 4,

    /// <summary>One named brand.</summary>
    Brand = 5,

    /// <summary>Every brand of the organization the grant belongs to.</summary>
    AllBrandsOfOrganization = 6,

    /// <summary>Every employee who shares a Directory Group with the holder of the grant.</summary>
    HolderGroup = 7
}

/// <summary>The relations a <see cref="ScopeKind.HolderGroup"/> row may select.</summary>
/// <remarks>
/// Mirrors the AccessManagement constant by value, for the same reason the scope kinds are
/// mirrored: the two modules are separately deployable and must not share a compiled type.
/// </remarks>
public static class HolderGroupSelectors
{
    /// <summary>The Directory Groups the holder is a member of.</summary>
    public const string MyUnits = "my_units";
}

public static class ScopeKinds
{
    public static ScopeDimension DimensionOf(ScopeKind kind) => kind switch
    {
        ScopeKind.Person or ScopeKind.DirectoryGroup or ScopeKind.EveryoneInOrganization
            or ScopeKind.Self or ScopeKind.HolderGroup
            => ScopeDimension.Person,
        ScopeKind.Brand or ScopeKind.AllBrandsOfOrganization
            => ScopeDimension.Brand,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unmapped scope kind.")
    };

    /// <summary>True when the kind names a single entity and therefore needs a value.</summary>
    public static bool RequiresValue(ScopeKind kind)
        => kind is ScopeKind.Person or ScopeKind.DirectoryGroup or ScopeKind.Brand or ScopeKind.HolderGroup;
}

public sealed record AuthorizationUser(string UserId, EntityStatus Status);

public sealed record AuthorizationOrganization(string OrganizationId, EntityStatus Status);

public sealed record AuthorizationProduct(string ProductId, EntityStatus Status);

public sealed record AuthorizationPermission(
    string PermissionKey,
    string ProductId,
    ScopeDimension TargetDimension,
    EntityStatus Status);

/// <summary>One scope row of one grant.</summary>
public sealed record AuthorizationScopeRow(string ScopeId, ScopeKind Kind, string? Value);

/// <summary>
/// One group holding one role: the unit that actually grants access, with the scope rows that
/// belong to it.
/// </summary>
public sealed record AuthorizationGrant(
    string GrantId,
    string GroupId,
    string GroupName,
    string RoleId,
    string RoleName,
    string OrganizationId,
    string ProductId,
    IReadOnlySet<string> PermissionKeys,
    IReadOnlyList<AuthorizationScopeRow> Scopes);

/// <remarks>
/// No department. Organizational structure reaches the engine as Directory Group membership,
/// which it asks about through the snapshot rather than carrying on the employee.
/// </remarks>
public sealed record AuthorizationEmployee(
    string EmployeeId,
    string OrganizationId,
    string? UserId);

public sealed record AuthorizationBrand(string BrandId, string OrganizationId);
