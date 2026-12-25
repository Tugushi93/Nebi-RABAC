namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Assignments;

/// <summary>One group holding one role: the unit that actually grants access.</summary>
public sealed record AssignmentResponse(
    string AssignmentId,
    string GroupId,
    string RoleId,
    string ProductId,
    string OrganizationId);
