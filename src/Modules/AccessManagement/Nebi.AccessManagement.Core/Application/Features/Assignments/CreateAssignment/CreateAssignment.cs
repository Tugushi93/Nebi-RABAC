using Nebi.AccessManagement.Core.Application.Features.Groups.UpdateGroup;
using Nebi.AccessManagement.Core.Application.Features.Roles.UpdateRole;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;

namespace Nebi.AccessManagement.Core.Application.Features.Assignments.CreateAssignment;

/// <param name="AssignmentId">Optional, so a deployment or a test can pin the identifier.</param>
public sealed record CreateAssignmentRequest(string RoleId, string? AssignmentId = null);

public sealed record AssignmentResponse(
    string AssignmentId,
    string GroupId,
    string RoleId,
    string ProductId,
    string OrganizationId);

/// <summary>
/// Assigns a role to a group, producing a assignment.
/// </summary>
/// <remarks>
/// The assignment is the unit that actually grants access, and it is also what scope rows hang off.
/// That is why it gets its own identifier here rather than being an anonymous link: a scope
/// belongs to this pairing of group and role, not to the role and not to the user.
/// </remarks>
internal sealed class CreateAssignmentHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public CreateAssignmentHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<AssignmentResponse> Handle(AccessContext context, string groupId, CreateAssignmentRequest request)
    {
        var guard = _guard.Require(context, AdministrativePermissions.AssignmentManage);
        if (!guard.Succeeded)
        {
            return OperationResult<AssignmentResponse>.From(guard);
        }

        var view = guard.Value!;
        var group = view.FindGroup(groupId);

        if (group is null || !UpdateGroupHandler.GroupBelongsToContext(group, context))
        {
            return OperationResult<AssignmentResponse>.NotFound("Group", groupId);
        }

        var role = view.FindRole(request.RoleId);
        if (role is null || !UpdateRoleHandler.RoleBelongsToContext(role, context))
        {
            return OperationResult<AssignmentResponse>.NotFound("Role", request.RoleId);
        }

        // Granting access to a group the actor is in would be granting it to themselves.
        var selfGrant = AccessContextGuard.RefuseSelfGrant(view, context.ActorId, groupId);
        if (!selfGrant.Succeeded)
        {
            return OperationResult<AssignmentResponse>.From(selfGrant);
        }

        if (view.GetAssignmentsOfGroup(groupId).Any(assignment => UpdateRoleHandler.Same(assignment.RoleId, request.RoleId)))
        {
            return OperationResult<AssignmentResponse>.Conflict(
                $"Role {request.RoleId} is already assigned to group {groupId}.");
        }

        var assignmentId = string.IsNullOrWhiteSpace(request.AssignmentId)
            ? "assignment-" + Guid.NewGuid().ToString("n")[..12]
            : request.AssignmentId.Trim();

        if (view.FindAssignment(assignmentId) is not null)
        {
            return OperationResult<AssignmentResponse>.Conflict(
                $"An assignment with identifier {assignmentId} already exists.");
        }

        var commit = _store.Commit(context.ToCommitContext(), draft =>
        {
            // The organization is taken from the group, which the guard has already confirmed
            // belongs to the context, and which the role must agree with. Storing it on the
            // assignment makes the tenant boundary the assignment's own fact rather than
            // something every later reader has to re-derive.
            draft.Assignments.Add(new Assignment(assignmentId, group.OrganizationId, group.GroupId, role.RoleId));

            return MutationOutcome.Changed(new AuditEntry(
                "assignment.created", nameof(Assignment), assignmentId, NewValue: group.GroupId + " -> " + role.RoleId));
        });

        return commit.Succeeded
            ? OperationResult<AssignmentResponse>.Success(new AssignmentResponse(
                assignmentId, group.GroupId, role.RoleId, group.ProductId, group.OrganizationId))
            : OperationResult<AssignmentResponse>.From(commit);
    }
}
