using Nebi.AccessManagement.Core.Application.Features.Groups.UpdateGroup;
using Nebi.AccessManagement.Core.Application.Features.Roles.UpdateRole;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;

namespace Nebi.AccessManagement.Core.Application.Features.Assignments.AssignRoleToGroup;

/// <param name="GrantId">Optional, so a deployment or a test can pin the identifier.</param>
public sealed record AssignRoleToGroupRequest(string RoleId, string? GrantId = null);

public sealed record GrantResponse(
    string GrantId,
    string GroupId,
    string RoleId,
    string ProductId,
    string OrganizationId);

/// <summary>
/// Assigns a role to a group, producing a grant.
/// </summary>
/// <remarks>
/// The grant is the unit that actually grants access, and it is also what scope rows hang off.
/// That is why it gets its own identifier here rather than being an anonymous link: a scope
/// belongs to this pairing of group and role, not to the role and not to the user.
/// </remarks>
internal sealed class AssignRoleToGroupHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public AssignRoleToGroupHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<GrantResponse> Handle(AccessContext context, string groupId, AssignRoleToGroupRequest request)
    {
        var guard = _guard.Require(context, AdministrativePermissions.AssignmentManage);
        if (!guard.Succeeded)
        {
            return OperationResult<GrantResponse>.From(guard);
        }

        var view = guard.Value!;
        var group = view.FindGroup(groupId);

        if (group is null || !UpdateGroupHandler.GroupBelongsToContext(group, context))
        {
            return OperationResult<GrantResponse>.NotFound("Group", groupId);
        }

        var role = view.FindRole(request.RoleId);
        if (role is null || !UpdateRoleHandler.Same(role.ProductId, context.ProductId))
        {
            return OperationResult<GrantResponse>.NotFound("Role", request.RoleId);
        }

        // Granting access to a group the actor is in would be granting it to themselves.
        var selfGrant = AccessContextGuard.RefuseSelfGrant(view, context.ActorId, groupId);
        if (!selfGrant.Succeeded)
        {
            return OperationResult<GrantResponse>.From(selfGrant);
        }

        if (view.GetGrantsOfGroup(groupId).Any(grant => UpdateRoleHandler.Same(grant.RoleId, request.RoleId)))
        {
            return OperationResult<GrantResponse>.Conflict(
                $"Role {request.RoleId} is already assigned to group {groupId}.");
        }

        var grantId = string.IsNullOrWhiteSpace(request.GrantId)
            ? "grant-" + Guid.NewGuid().ToString("n")[..12]
            : request.GrantId.Trim();

        if (view.FindGrant(grantId) is not null)
        {
            return OperationResult<GrantResponse>.Conflict($"A grant with identifier {grantId} already exists.");
        }

        var commit = _store.Commit(context.ToCommitContext(), draft =>
        {
            draft.GroupRoles.Add(new GroupRole(grantId, group.GroupId, role.RoleId));

            return MutationOutcome.Changed(new AuditEntry(
                "grant.created", nameof(GroupRole), grantId, NewValue: group.GroupId + " -> " + role.RoleId));
        });

        return commit.Succeeded
            ? OperationResult<GrantResponse>.Success(new GrantResponse(
                grantId, group.GroupId, role.RoleId, group.ProductId, group.OrganizationId))
            : OperationResult<GrantResponse>.From(commit);
    }
}
