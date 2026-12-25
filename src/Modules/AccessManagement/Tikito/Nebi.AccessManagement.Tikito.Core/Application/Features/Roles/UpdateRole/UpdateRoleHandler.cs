using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Tikito.Core.Application;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Roles;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Roles.UpdateRole;

/// <summary>Renames a Tikito role.</summary>
public sealed class UpdateRoleHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public UpdateRoleHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<RoleResponse> Handle(TikitoRequestContext context, string roleId, UpdateRoleCommand command)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(command);

        var guard = _guard.Require(context, AdministrativePermissions.RoleManage);
        if (!guard.Succeeded)
        {
            return OperationResult<RoleResponse>.From(guard);
        }

        if (string.IsNullOrWhiteSpace(command.Name))
        {
            return OperationResult<RoleResponse>.Invalid("A role name is required.");
        }

        var view = guard.Value!;
        var existing = view.FindRole(roleId);

        if (existing is null || !RoleOwnership.BelongsTo(existing, context))
        {
            return OperationResult<RoleResponse>.NotFound("Role", roleId);
        }

        var updated = existing with { Name = command.Name.Trim() };

        var commit = _store.Commit(context.ToCommitContext(), draft =>
        {
            var index = draft.Roles.FindIndex(role => Identifiers.Same(role.RoleId, roleId));
            if (index < 0)
            {
                return MutationOutcome.Rejected(OperationResult.NotFound("Role", roleId));
            }

            draft.Roles[index] = updated;

            return MutationOutcome.Changed(new AuditEntry(
                "role.updated", nameof(Role), roleId, existing.Name, updated.Name));
        });

        return commit.Succeeded
            ? OperationResult<RoleResponse>.Success(RoleResponse.Describe(updated, view.GetRolePermissions(roleId)))
            : OperationResult<RoleResponse>.From(commit);
    }
}
