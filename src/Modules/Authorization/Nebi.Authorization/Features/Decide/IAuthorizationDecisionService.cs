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
/// The assignments that produced an Allow, or that were considered for a scope denial. Diagnostic
/// only; the proxy does not read it.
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
