using Nebi.AccessManagement.Core.Application.Features.Scopes.ConfigureGrantScope;

namespace Nebi.AccessManagement.Presentation.Endpoints;

/// <summary>
/// The JSON request bodies of the Access Management API.
/// </summary>
/// <remarks>
/// <para>
/// Every operation is a POST carrying one body, including the reads. The context a use case needs
/// — which product, which organization, which group — travels in the body rather than in the
/// route, so an operation has one input shape instead of input scattered across path, query and
/// body, and adding an input to a use case does not change its URL.
/// </para>
/// <para>
/// What is <b>never</b> in these bodies is who is asking. The acting administrator comes from the
/// authenticated principal's <c>sub</c> claim and nothing else. A body field naming the actor
/// would let any caller act as any administrator and would turn the audit trail into a record of
/// what the caller claimed rather than of who acted.
/// </para>
/// <para>
/// The product and organization here are untrusted input. They say which context the caller wants
/// to act in; whether they may is decided by <c>AccessContextGuard</c>, which resolves both and
/// then checks the actor's administrative permission in that organization. Naming a product or
/// organization in a body grants nothing.
/// </para>
/// <para>
/// The <c>Body</c> suffix is deliberate and uniform: these types are the wire contract, and
/// naming them apart from the use cases' own request records keeps the two from being confused
/// when both appear in one file.
/// </para>
/// </remarks>
internal static class AccessManagementRequestContracts;

// ---- products -------------------------------------------------------------------------------

/// <param name="OrganizationId">The organization to list the catalog for.</param>
public sealed record ListProductsBody(string OrganizationId);

public sealed record GetProductBody(string OrganizationId, string ProductId);

// ---- users ----------------------------------------------------------------------------------

public sealed record ListProductUsersBody(string ProductId, string OrganizationId);

public sealed record GetUserAccessBody(string ProductId, string OrganizationId, string UserId);

// ---- groups ---------------------------------------------------------------------------------

public sealed record ListGroupsBody(string ProductId, string OrganizationId);

public sealed record GetGroupBody(string ProductId, string OrganizationId, string GroupId);

/// <param name="GroupId">Optional. Generated when omitted.</param>
public sealed record CreateGroupBody(string ProductId, string OrganizationId, string Name, string? GroupId = null);

public sealed record UpdateGroupBody(string ProductId, string OrganizationId, string GroupId, string Name);

public sealed record DeleteGroupBody(string ProductId, string OrganizationId, string GroupId);

// ---- group membership ---------------------------------------------------------------------

public sealed record ListGroupMembersBody(string ProductId, string OrganizationId, string GroupId);

public sealed record AddGroupMemberBody(string ProductId, string OrganizationId, string GroupId, string UserId);

public sealed record RemoveGroupMemberBody(string ProductId, string OrganizationId, string GroupId, string UserId);

// ---- roles ----------------------------------------------------------------------------------

public sealed record ListRolesBody(string ProductId, string OrganizationId);

public sealed record GetRoleBody(string ProductId, string OrganizationId, string RoleId);

/// <param name="RoleId">Optional. Generated when omitted.</param>
public sealed record CreateRoleBody(string ProductId, string OrganizationId, string Name, string? RoleId = null);

public sealed record UpdateRoleBody(string ProductId, string OrganizationId, string RoleId, string Name);

public sealed record DeleteRoleBody(string ProductId, string OrganizationId, string RoleId);

// ---- permissions ----------------------------------------------------------------------------

public sealed record ListPermissionsBody(string ProductId, string OrganizationId);

public sealed record AttachPermissionBody(string ProductId, string OrganizationId, string RoleId, string PermissionKey);

public sealed record RemovePermissionBody(string ProductId, string OrganizationId, string RoleId, string PermissionKey);

// ---- assignments ----------------------------------------------------------------------------

/// <param name="GrantId">Optional. Generated when omitted.</param>
public sealed record AssignRoleBody(
    string ProductId,
    string OrganizationId,
    string GroupId,
    string RoleId,
    string? GrantId = null);

public sealed record RemoveRoleBody(string ProductId, string OrganizationId, string GroupId, string RoleId);

// ---- scopes ---------------------------------------------------------------------------------

public sealed record GetGrantScopeBody(string ProductId, string OrganizationId, string GrantId);

/// <param name="Scopes">
/// The complete set of scope rows. Replacing rather than appending is what makes a narrowing
/// change take effect in one commit.
/// </param>
public sealed record ConfigureGrantScopeBody(
    string ProductId,
    string OrganizationId,
    string GrantId,
    IReadOnlyList<ScopeRowRequest> Scopes);

public sealed record RemoveGrantScopeBody(string ProductId, string OrganizationId, string GrantId);

// ---- audit ----------------------------------------------------------------------------------

/// <param name="Take">How many records to return, newest first. Defaults to 100 when omitted.</param>
public sealed record GetAuditHistoryBody(string ProductId, string OrganizationId, int? Take = null);
