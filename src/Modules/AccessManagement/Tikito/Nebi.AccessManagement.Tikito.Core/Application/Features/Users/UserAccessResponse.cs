namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Users;

/// <summary>
/// What one user has configured in Tikito and one organization, and what of it currently works.
/// </summary>
/// <remarks>
/// <para>
/// The two are different questions and this answers both separately, because answering them as
/// one was misleading. A membership that has been switched off does not delete anything: the
/// person still <em>has</em> what was configured for them, and will have it again when the switch
/// goes back on. What they cannot do is use it now.
/// </para>
/// <para>
/// <b>This is a read for humans, not an authorization check.</b> A scope-bearing key in
/// <paramref name="EffectivePermissions"/> says a reach is configured for it, never that every
/// target is within that reach. Only <c>POST /authz/decide</c> answers that, and only for one
/// named target at a time. <paramref name="Assignments"/> carries the reach of each assignment so
/// the difference is visible rather than assumed.
/// </para>
/// </remarks>
/// <param name="Reason">
/// The overall context, using the existing decision reason codes: <c>allowed</c> when every
/// condition holds, otherwise the first that failed. It describes the context, never the
/// configuration.
/// </param>
/// <param name="ConfiguredPermissions">
/// What the configuration grants, through OrganizationMembership, GroupMembership, Group,
/// Assignment, Role and RolePermission. Distinct and ordered. Present whatever the context says.
/// </param>
/// <param name="EffectivePermissions">
/// What is usable right now. Always a subset of <paramref name="ConfiguredPermissions"/>: it is
/// built by filtering that list, never assembled separately.
/// </param>
/// <param name="IneffectivePermissions">
/// Exactly the difference between the two lists, each with the reason.
/// </param>
public sealed record UserAccessResponse(
    string UserId,
    string ProductId,
    string OrganizationId,
    string UserStatus,
    string? MembershipStatus,
    string OrganizationStatus,
    string ProductStatus,
    bool IsProductEnabled,
    string Reason,
    IReadOnlyList<string> ConfiguredPermissions,
    IReadOnlyList<string> EffectivePermissions,
    IReadOnlyList<IneffectivePermissionResponse> IneffectivePermissions,
    IReadOnlyList<UserAssignmentResponse> Assignments);

/// <param name="Reason">
/// An existing decision reason code. The context reason when the whole context is off, otherwise
/// the one that belongs to this key alone: <c>no_scope_row</c> when a scope-bearing key has no
/// reach on any assignment carrying it, or <c>unknown_permission</c> when the catalogue no longer
/// offers it.
/// </param>
public sealed record IneffectivePermissionResponse(string PermissionKey, string Reason);

/// <param name="PermissionKeys">The keys this assignment's role carries. Provenance for the lists above.</param>
/// <param name="Scopes">
/// The reach configured on this assignment. Empty for an unscoped product, and empty for a
/// scope-bearing permission that has not been given a reach.
/// </param>
public sealed record UserAssignmentResponse(
    string AssignmentId,
    string GroupId,
    string GroupName,
    string RoleId,
    string RoleName,
    IReadOnlyList<string> PermissionKeys,
    IReadOnlyList<UserAssignmentScopeResponse> Scopes);

/// <param name="Value">Absent for the kinds that take their meaning from the asker and the assignment.</param>
public sealed record UserAssignmentScopeResponse(string Kind, string? Value);
