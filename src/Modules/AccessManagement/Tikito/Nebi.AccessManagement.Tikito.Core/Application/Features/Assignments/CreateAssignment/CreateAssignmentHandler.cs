using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Tikito.Core.Application;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Assignments;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Assignments.CreateAssignment;

/// <summary>
/// Assigns a Tikito role to a Tikito group.
/// </summary>
/// <remarks>
/// The assignment is the unit that actually grants access, and it is also what scope rows hang
/// off. That is why it gets its own identifier here rather than being an anonymous link: a scope
/// belongs to this pairing of group and role, not to the role and not to the user.
/// </remarks>
public sealed class CreateAssignmentHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public CreateAssignmentHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<AssignmentResponse> Handle(TikitoRequestContext context, string groupId, CreateAssignmentCommand command)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(command);

        var guard = _guard.Require(context, AdministrativePermissions.AssignmentManage);
        if (!guard.Succeeded)
        {
            return OperationResult<AssignmentResponse>.From(guard);
        }

        var view = guard.Value!;
        var group = view.FindGroup(groupId);

        if (group is null || !GroupOwnership.BelongsTo(group, context))
        {
            return OperationResult<AssignmentResponse>.NotFound("Group", groupId);
        }

        var role = view.FindRole(command.RoleId);
        if (role is null || !RoleOwnership.BelongsTo(role, context))
        {
            return OperationResult<AssignmentResponse>.NotFound("Role", command.RoleId);
        }

        // Granting access to a group the actor is in would be granting it to themselves.
        var selfGrant = AccessContextGuard.RefuseSelfGrant(view, context.ActorId, groupId);
        if (!selfGrant.Succeeded)
        {
            return OperationResult<AssignmentResponse>.From(selfGrant);
        }

        if (view.GetAssignmentsOfGroup(groupId).Any(assignment => Identifiers.Same(assignment.RoleId, command.RoleId)))
        {
            return OperationResult<AssignmentResponse>.Conflict(
                $"Role {command.RoleId} is already assigned to group {groupId}.");
        }

        var assignmentId = string.IsNullOrWhiteSpace(command.AssignmentId)
            ? "assignment-" + Guid.NewGuid().ToString("n")[..12]
            : command.AssignmentId.Trim();

        if (view.FindAssignment(assignmentId) is not null)
        {
            return OperationResult<AssignmentResponse>.Conflict(
                $"An assignment with identifier {assignmentId} already exists.");
        }

        var commit = _store.Commit(context.ToCommitContext(), draft =>
        {
            // The organization is taken from the group, which the guard has already confirmed
            // belongs to the context, and which the role must agree with. Storing it on the
            // assignment makes the tenant boundary the assignment own fact rather than something
            // every later reader has to re-derive.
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
