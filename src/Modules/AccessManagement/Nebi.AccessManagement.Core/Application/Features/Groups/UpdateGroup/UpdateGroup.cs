using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.Domain.Services;

namespace Nebi.AccessManagement.Core.Application.Features.Groups.UpdateGroup;

public sealed record UpdateGroupRequest(string Name);

internal sealed class UpdateGroupHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public UpdateGroupHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<GroupResponse> Handle(AccessContext context, string groupId, UpdateGroupRequest request)
    {
        var guard = _guard.Require(context, AdministrativePermissions.GroupManage);
        if (!guard.Succeeded)
        {
            return OperationResult<GroupResponse>.From(guard);
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return OperationResult<GroupResponse>.Invalid("A group name is required.");
        }

        var view = guard.Value!;
        var existing = view.FindGroup(groupId);

        if (existing is null || !GroupBelongsToContext(existing, context))
        {
            return OperationResult<GroupResponse>.NotFound("Group", groupId);
        }

        var updated = existing with { Name = request.Name.Trim() };

        // The same uniqueness rule as creation, minus this group itself: renaming a group to the
        // name it already has — or to a different capitalisation of it — is not a collision.
        if (view.GetGroups(context.ProductId, context.OrganizationId)
                .Any(other => !Same(other.GroupId, groupId) && DisplayNames.Same(other.Name, updated.Name)))
        {
            return OperationResult<GroupResponse>.Conflict(
                $"A group named '{updated.Name}' already exists in {context.ProductId} for organization " +
                $"{context.OrganizationId}.");
        }

        var commit = _store.Commit(context.ToCommitContext(), draft =>
        {
            var index = draft.Groups.FindIndex(group => Same(group.GroupId, groupId));
            if (index < 0)
            {
                return MutationOutcome.Rejected(OperationResult.NotFound("Group", groupId));
            }

            draft.Groups[index] = updated;

            return MutationOutcome.Changed(new AuditEntry(
                "group.updated",
                nameof(Group),
                groupId,
                existing.Name,
                updated.Name));
        });

        return commit.Succeeded
            ? OperationResult<GroupResponse>.Success(new GroupResponse(
                updated.GroupId,
                updated.Name,
                updated.ProductId,
                updated.OrganizationId,
                view.GetGroupMembers(groupId),
                [.. view.GetAssignmentsOfGroup(groupId).Select(assignment => assignment.RoleId)]))
            : OperationResult<GroupResponse>.From(commit);
    }

    internal static bool GroupBelongsToContext(Group group, AccessContext context)
        => Same(group.ProductId, context.ProductId) && Same(group.OrganizationId, context.OrganizationId);

    internal static bool Same(string? left, string? right)
        => left is not null && right is not null && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
