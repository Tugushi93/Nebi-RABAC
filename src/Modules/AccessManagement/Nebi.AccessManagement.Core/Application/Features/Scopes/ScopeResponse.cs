namespace Nebi.AccessManagement.Core.Application.Features.Scopes;

/// <param name="Value">Absent for kinds that name no single entity, such as Self.</param>
public sealed record ScopeRowResponse(string ScopeId, string Kind, string? Value);

/// <summary>
/// The reach of one grant.
/// </summary>
/// <remarks>
/// Scope is read and written per grant, never per role and never per user. That is the whole
/// point of the grant having an identity: the same role assigned to two groups can reach two
/// different sets of people.
/// </remarks>
public sealed record GrantScopeResponse(
    string GrantId,
    string GroupId,
    string RoleId,
    IReadOnlyList<ScopeRowResponse> Scopes);
