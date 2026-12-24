using Nebi.AccessManagement.Core.Application.Features.Scopes.ConfigureAssignmentScope;

namespace Nebi.AccessManagement.Presentation.Endpoints;

/// <summary>
/// The JSON request bodies of the Access Management API.
/// </summary>
/// <remarks>
/// <para>
/// Only methods that carry a body have one, and a body carries only the <b>representation of the
/// resource</b>: a name, a permission set. The context an operation runs in — which product,
/// which organization — travels in the query string on every route, including the writes, so one
/// rule covers the whole surface and a <c>GET</c> never needs a body to say what it is reading.
/// </para>
/// <para>
/// Identifiers of the thing being acted on are route parameters: <c>/groups/{groupId}</c>,
/// <c>/roles/{roleId}/permissions/{permissionKey}</c>. A relationship is addressed by its two
/// ends and configured with <c>PUT</c>, which is what makes it idempotent.
/// </para>
/// <para>
/// What is <b>never</b> in a body, a query string or a route is who is asking. The acting
/// administrator comes from the authenticated principal's <c>sub</c> claim and nothing else. A
/// field naming the actor would let any caller act as any administrator and would turn the audit
/// trail into a record of what the caller claimed rather than of who acted.
/// </para>
/// <para>
/// The product and organization in the query are untrusted input. They say which context the
/// caller wants to act in; whether they may is decided by <c>AccessContextGuard</c>, which
/// resolves both and then checks the actor's administrative permission in that organization.
/// Naming a product or organization grants nothing.
/// </para>
/// </remarks>
internal static class AccessManagementRequestContracts;

// ---- groups -------------------------------------------------------------------------------

/// <param name="GroupId">Optional. Generated when omitted.</param>
public sealed record CreateGroupBody(string Name, string? GroupId = null);

public sealed record RenameGroupBody(string Name);

// ---- roles --------------------------------------------------------------------------------

/// <param name="RoleId">Optional. Generated when omitted.</param>
/// <param name="PermissionKeys">
/// Optional. Keys from the product's own catalog to attach as the role is created.
/// </param>
public sealed record CreateRoleBody(string Name, string? RoleId = null, IReadOnlyList<string>? PermissionKeys = null);

public sealed record RenameRoleBody(string Name);

// ---- scopes -------------------------------------------------------------------------------

/// <param name="Scopes">
/// The complete set of scope rows. Replacing rather than appending is what makes a narrowing
/// change take effect in one commit, and what makes <c>PUT</c> the right method for it.
/// </param>
public sealed record ConfigureAssignmentScopeBody(IReadOnlyList<ScopeRowRequest> Scopes);
