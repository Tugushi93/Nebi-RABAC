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
    /// The permission keys a user effectively holds in one organization and product.
    /// </summary>
    /// <remarks>
    /// Scope-bearing keys appear here because the user holds them, not because every target is
    /// reachable. Reach is only ever decided per target by <see cref="Decide"/>. This exists for
    /// the AccessManagement "get user access" screen and must not be used as an authorization
    /// check.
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
/// The grants that produced an Allow, or that were considered for a scope denial. Diagnostic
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

/// <param name="Reason">
/// <c>allowed</c> when the context resolved, otherwise the reason the user has no access at all
/// in this context. An empty key list with <c>allowed</c> means the user is known here but holds
/// nothing.
/// </param>
public sealed record EffectivePermissionsResult(
    string Reason,
    IReadOnlyList<string> PermissionKeys,
    IReadOnlyList<EffectiveGrantSummary> Grants);

/// <param name="ScopeSummaries">One line per scope row, for display. Not a scope contract.</param>
public sealed record EffectiveGrantSummary(
    string GrantId,
    string GroupId,
    string GroupName,
    string RoleId,
    string RoleName,
    IReadOnlyList<string> PermissionKeys,
    IReadOnlyList<string> ScopeSummaries);
