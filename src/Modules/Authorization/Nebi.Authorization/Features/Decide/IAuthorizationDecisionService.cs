using Nebi.Authorization.Common.Errors;
namespace Nebi.Authorization.Features.Decide;

/// <summary>
/// The public surface of the Authorization module. Everything else in this assembly is internal.
/// </summary>
/// <remarks>
/// The AccessManagement module uses this to authorize its own administrative operations, in
/// process. It is the only way into the engine from outside the module.
/// </remarks>
public interface IAuthorizationDecisionService
{
    AuthorizationDecisionResult Decide(AuthorizationDecisionInput input);

    /// <summary>
    /// What a user has configured, and what of it is currently effective, in one organization
    /// and product.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Configured and effective are different questions and this answers both. Configuration
    /// survives a switched-off account, membership, organization or product; effectiveness does
    /// not. An administrator needs to see the first to understand what will come back, and the
    /// second to understand what works now.
    /// </para>
    /// <para>
    /// A scope-bearing key in the effective list means a reach is configured for it, not that
    /// every target is within that reach. Reach is only ever decided per target by
    /// <see cref="Decide"/>. This exists for the AccessManagement "get user access" screen and
    /// must not be used as an authorization check.
    /// </para>
    /// </remarks>
    EffectivePermissionsResult GetEffectivePermissions(EffectivePermissionsInput input);

    /// <summary>
    /// The resource scope a user may exercise one permission over, for a product service that
    /// has to filter a collection.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The same gates as <see cref="Decide"/>, the same assignments, and the same-assignment
    /// invariant: only rows of assignments that carry the permission contribute. What comes back
    /// is a description of the reach — directory groups, persons, brands, or the whole
    /// organization — never the resources themselves. Applying it to a query is the product's
    /// job; this service holds no product data.
    /// </para>
    /// <para>
    /// A denial here is the denial <see cref="Decide"/> would give for every target. An Allow
    /// says which of three shapes the reach has: unscoped (the permission has no dimension),
    /// restricted (the listed identifiers and nothing else), or unrestricted (an explicit
    /// EveryoneInOrganization or AllBrandsOfOrganization row).
    /// </para>
    /// </remarks>
    ScopeResolutionResult ResolveScope(ScopeResolutionInput input);
}

/// <summary>The inputs of one decision, as received from the proxy.</summary>
public sealed record AuthorizationDecisionInput
{
    public required string UserId { get; init; }

    public required string OrganizationId { get; init; }

    public required string ProductId { get; init; }

    public required string PermissionKey { get; init; }

    /// <summary>The dimension of the requested target, when one was sent.</summary>
    public string? TargetType { get; init; }

    public string? TargetId { get; init; }
}

/// <summary>The outcome of one decision.</summary>
/// <param name="Via">
/// The assignments that produced an Allow, or that were considered for a scope denial, in a
/// fixed order. Diagnostic only; the proxy does not read it.
/// </param>
public sealed record AuthorizationDecisionResult(bool Allowed, string Reason, IReadOnlyList<string> Via)
{
    public static AuthorizationDecisionResult Allow(params string[] via)
        => new(true, DecisionReasonCodes.Allowed, via);

    public static AuthorizationDecisionResult Deny(string reason, params string[] via)
        => new(false, reason, via);
}

public sealed record EffectivePermissionsInput
{
    public required string UserId { get; init; }

    public required string OrganizationId { get; init; }

    public required string ProductId { get; init; }
}

/// <summary>
/// What a user holds in one organization and product, as an administrator needs to see it.
/// </summary>
/// <param name="Reason">
/// The overall context: <c>allowed</c> when every gate holds, otherwise the reason the user can
/// currently do nothing here at all. It describes the <em>context</em>, never the configuration:
/// a user whose membership is switched off still has whatever was configured for them.
/// </param>
/// <param name="ConfiguredPermissions">
/// What the configuration grants, reached through membership, group, assignment and role. Present
/// whatever the context says, because the configuration is what an administrator is inspecting
/// and switching an account or a membership off deletes none of it.
/// </param>
/// <param name="EffectivePermissions">
/// What is currently usable: the configured keys that survive every context gate, are still
/// active in the catalog, and — for a scope-bearing key — have a reach configured on an
/// assignment that carries them. Always a subset of <paramref name="ConfiguredPermissions"/>.
/// </param>
/// <param name="IneffectivePermissions">
/// Exactly the difference between the two lists, each with the reason it is not currently usable.
/// The lists say <em>what</em>; this says <em>why</em>, which neither list can carry.
/// </param>
public sealed record EffectivePermissionsResult(
    string Reason,
    AccessContextSummary Context,
    IReadOnlyList<string> ConfiguredPermissions,
    IReadOnlyList<string> EffectivePermissions,
    IReadOnlyList<IneffectivePermission> IneffectivePermissions,
    IReadOnlyList<EffectiveAssignmentSummary> Assignments);

/// <summary>
/// The state of each condition the context depends on, reported separately so an administrator
/// can see which one to act on.
/// </summary>
/// <param name="MembershipStatus">
/// <c>null</c> when the user has no membership of this organization at all, which is a different
/// fact from holding one that has been switched off.
/// </param>
/// <param name="IsProductEnabled">
/// Whether the organization's subscription to the product is active, independently of
/// <paramref name="ProductStatus"/>, which is the product's own global status.
/// </param>
public sealed record AccessContextSummary(
    string UserStatus,
    string OrganizationStatus,
    string? MembershipStatus,
    string ProductStatus,
    bool IsProductEnabled);

/// <param name="Reason">
/// An existing decision reason code: the context reason when the whole context is off, otherwise
/// the per-permission one — <c>no_scope_row</c> for a scope-bearing key with no reach configured
/// on any assignment that carries it, or <c>unknown_permission</c> for a key the catalog no
/// longer offers.
/// </param>
public sealed record IneffectivePermission(string PermissionKey, string Reason);

/// <param name="Scopes">
/// The reach configured on this assignment, as rows. An administrator reading a scope-bearing key
/// in the effective list needs these to know what it reaches; the key alone never implies every
/// resource.
/// </param>
public sealed record EffectiveAssignmentSummary(
    string AssignmentId,
    string GroupId,
    string GroupName,
    string RoleId,
    string RoleName,
    IReadOnlyList<string> PermissionKeys,
    IReadOnlyList<AssignmentScopeSummary> Scopes);

/// <param name="Value">Absent for the kinds that take their meaning from the asker.</param>
public sealed record AssignmentScopeSummary(string Kind, string? Value);

// ---- collection scope resolution -------------------------------------------------------------------

/// <summary>The inputs of one scope resolution: the same context a decision takes, without a target.</summary>
public sealed record ScopeResolutionInput
{
    public required string UserId { get; init; }

    public required string OrganizationId { get; init; }

    public required string ProductId { get; init; }

    public required string PermissionKey { get; init; }
}

/// <summary>The shape of a resolved reach.</summary>
public static class ResolvedScopeKinds
{
    /// <summary>The permission declares no dimension: it is exercised over the collection as a whole.</summary>
    public const string Unscoped = "Unscoped";

    /// <summary>Exactly the listed identifiers, and nothing else. The lists may be empty.</summary>
    public const string Restricted = "Restricted";

    /// <summary>An explicit EveryoneInOrganization or AllBrandsOfOrganization row: every resource of the organization in this product.</summary>
    public const string Unrestricted = "Unrestricted";
}

/// <summary>
/// The outcome of one scope resolution.
/// </summary>
/// <param name="Allowed">
/// False when the permission cannot be exercised at all here: a context gate failed, the key is
/// unknown or foreign, no assignment carries it, or none that does has a reach of its dimension.
/// Then <paramref name="Scope"/> is <c>null</c> and <paramref name="Reason"/> says why.
/// </param>
/// <param name="Via">
/// The assignments the reach was collected from — those that carry the permission and, for a
/// scoped key, contributed at least one row of its dimension — in a fixed order.
/// </param>
public sealed record ScopeResolutionResult(
    bool Allowed,
    string Reason,
    ResolvedScope? Scope,
    IReadOnlyList<string> Via)
{
    public static ScopeResolutionResult Deny(string reason, params string[] via) => new(false, reason, null, via);

    public static ScopeResolutionResult Allow(ResolvedScope scope, params string[] via)
        => new(true, DecisionReasonCodes.Allowed, scope, via);
}

/// <summary>
/// A reach, described so a product service can apply it to its own query.
/// </summary>
/// <param name="Dimension"><c>None</c>, <c>Person</c> or <c>Brand</c>, as the permission declares it.</param>
/// <param name="Kind">One of <see cref="ResolvedScopeKinds"/>.</param>
/// <param name="PersonIds">
/// Person dimension: explicitly named employees, plus the caller's own records for a Self row.
/// Only records that exist in the organization.
/// </param>
/// <param name="DirectoryGroupIds">
/// Person dimension: the prepared directory groups named by the rows. Which employees each
/// contains is the directory's answer, which the product asks the directory for.
/// </param>
/// <param name="EveryoneInOrganization">Person dimension: an explicit EveryoneInOrganization row was found.</param>
/// <param name="BrandIds">
/// Brand dimension: the brands in reach that are currently available in this product. For an
/// AllBrandsOfOrganization row this is every available brand at the time of resolution.
/// </param>
/// <param name="AllBrandsOfOrganization">Brand dimension: an explicit AllBrandsOfOrganization row was found.</param>
public sealed record ResolvedScope(
    string Dimension,
    string Kind,
    IReadOnlyList<string> PersonIds,
    IReadOnlyList<string> DirectoryGroupIds,
    bool EveryoneInOrganization,
    IReadOnlyList<string> BrandIds,
    bool AllBrandsOfOrganization);
