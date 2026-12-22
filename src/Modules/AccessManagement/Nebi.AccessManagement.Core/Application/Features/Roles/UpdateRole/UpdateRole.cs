using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;

namespace Nebi.AccessManagement.Core.Application.Features.Roles.UpdateRole;

public sealed record UpdateRoleRequest(string Name);

internal sealed class UpdateRoleHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public UpdateRoleHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<RoleResponse> Handle(AccessContext context, string roleId, UpdateRoleRequest request)
    {
        var guard = _guard.Require(context, AdministrativePermissions.RoleManage);
        if (!guard.Succeeded)
        {
            return OperationResult<RoleResponse>.From(guard);
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return OperationResult<RoleResponse>.Invalid("A role name is required.");
        }

        var view = guard.Value!;
        var existing = view.FindRole(roleId);

        if (existing is null || !Same(existing.ProductId, context.ProductId))
        {
            return OperationResult<RoleResponse>.NotFound("Role", roleId);
        }

        var updated = existing with { Name = request.Name.Trim() };

        var commit = _store.Commit(context.ToCommitContext(), draft =>
        {
            var index = draft.Roles.FindIndex(role => Same(role.RoleId, roleId));
            if (index < 0)
            {
                return MutationOutcome.Rejected(OperationResult.NotFound("Role", roleId));
            }

            draft.Roles[index] = updated;

            return MutationOutcome.Changed(new AuditEntry(
                "role.updated", nameof(Role), roleId, existing.Name, updated.Name));
        });

        return commit.Succeeded
            ? OperationResult<RoleResponse>.Success(new RoleResponse(
                updated.RoleId, updated.Name, updated.ProductId, view.GetRolePermissions(roleId)))
            : OperationResult<RoleResponse>.From(commit);
    }

    internal static bool Same(string? left, string? right)
        => left is not null && right is not null && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
