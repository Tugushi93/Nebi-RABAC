namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Assignments.CreateAssignment;

/// <param name="AssignmentId">Optional, so a deployment or a test can pin the identifier.</param>
public sealed record CreateAssignmentCommand(string RoleId, string? AssignmentId = null);
