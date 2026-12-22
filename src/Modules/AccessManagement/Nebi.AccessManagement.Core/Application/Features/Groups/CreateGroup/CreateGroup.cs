using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;

namespace Nebi.AccessManagement.Core.Application.Features.Groups.CreateGroup;

/// <param name="GroupId">
/// Optional. Supplying one makes a deployment reproducible and lets a test assert on a known
/// identifier; omitting it has the module generate a unique one.
/// </param>
public sealed record CreateGroupRequest(string Name, string? GroupId = null);

internal sealed class CreateGroupHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public CreateGroupHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<GroupResponse> Handle(AccessContext context, CreateGroupRequest request)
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
        var groupId = string.IsNullOrWhiteSpace(request.GroupId)
            ? "grp-" + Guid.NewGuid().ToString("n")[..12]
            : request.GroupId.Trim();

        if (view.FindGroup(groupId) is not null)
        {
            return OperationResult<GroupResponse>.Conflict($"A group with identifier '{groupId}' already exists.");
        }

        // The group carries the product and organization, so the context is captured here once
        // and every later question about reach answers itself from the group.
        var group = new Group(groupId, request.Name.Trim(), context.ProductId, context.OrganizationId);

        var commit = _store.Commit(context.ToCommitContext(), draft =>
        {
            draft.Groups.Add(group);

            return MutationOutcome.Changed(new AuditEntry(
                "group.created",
                nameof(Group),
                groupId,
                NewValue: group.Name));
        });

        return commit.Succeeded
            ? OperationResult<GroupResponse>.Success(new GroupResponse(
                group.GroupId, group.Name, group.ProductId, group.OrganizationId, [], []))
            : OperationResult<GroupResponse>.From(commit);
    }
}
