using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Tikito.Core.Application;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Groups;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Groups.CreateGroup;

/// <summary>Creates a Tikito group in one organization.</summary>
public sealed class CreateGroupHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public CreateGroupHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<GroupResponse> Handle(TikitoRequestContext context, CreateGroupCommand command)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(command);

        var guard = _guard.Require(context, AdministrativePermissions.GroupManage);
        if (!guard.Succeeded)
        {
            return OperationResult<GroupResponse>.From(guard);
        }

        if (CreateGroupValidator.Validate(command) is { } invalid)
        {
            return OperationResult<GroupResponse>.Invalid(invalid);
        }

        var view = guard.Value!;
        var groupId = string.IsNullOrWhiteSpace(command.GroupId)
            ? "grp-" + Guid.NewGuid().ToString("n")[..12]
            : command.GroupId.Trim();

        if (view.FindGroup(groupId) is not null)
        {
            return OperationResult<GroupResponse>.Conflict($"A group with identifier '{groupId}' already exists.");
        }

        // The group carries the product and organization, so the context is captured here once
        // and every later question about reach answers itself from the group.
        var group = new Group(groupId, command.Name.Trim(), context.ProductId, context.OrganizationId);

        // A name is unique within its own organization and product, as a role name is. Two groups
        // an administrator cannot tell apart in a list are how somebody ends up in the wrong one.
        // The same name in another organization or another product is a different group and none
        // of this one business.
        if (view.GetGroups(context.ProductId, context.OrganizationId)
                .Any(existing => DisplayNames.Same(existing.Name, group.Name)))
        {
            return OperationResult<GroupResponse>.Conflict(
                $"A group named '{group.Name}' already exists in {context.ProductId} for organization " +
                $"{context.OrganizationId}.");
        }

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
