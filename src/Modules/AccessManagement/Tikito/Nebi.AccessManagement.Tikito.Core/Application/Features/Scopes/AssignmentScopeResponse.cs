namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Scopes;

/// <param name="Value">Absent for kinds that name no single entity, such as Self.</param>
public sealed record AssignmentScopeRowResponse(string AssignmentScopeId, string Kind, string? Value);

/// <summary>
/// The reach of one assignment.
/// </summary>
/// <remarks>
/// Scope is read and written per assignment, never per role and never per user. That is the whole
/// point of the assignment having an identity: the same role assigned to two groups can reach two
/// different sets of people.
/// </remarks>
public sealed record AssignmentScopeResponse(
    string AssignmentId,
    string GroupId,
    string RoleId,
    IReadOnlyList<AssignmentScopeRowResponse> Scopes);
