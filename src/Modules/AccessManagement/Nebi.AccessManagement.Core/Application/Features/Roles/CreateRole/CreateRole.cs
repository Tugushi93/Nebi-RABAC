using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;

namespace Nebi.AccessManagement.Core.Application.Features.Roles.CreateRole;

public sealed record CreateRoleRequest(string Name, string? RoleId = null);

internal sealed class CreateRoleHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public CreateRoleHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<RoleResponse> Handle(AccessContext context, CreateRoleRequest request)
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
        var roleId = string.IsNullOrWhiteSpace(request.RoleId)
            ? "role-" + Guid.NewGuid().ToString("n")[..12]
            : request.RoleId.Trim();

        if (view.FindRole(roleId) is not null)
        {
            return OperationResult<RoleResponse>.Conflict($"A role with identifier {roleId} already exists.");
        }

        // A role belongs to a product but not to an organization: the same role definition is
        // reusable across the organizations of its product, and the grant supplies the
        // organization.
        var role = new Role(roleId, request.Name.Trim(), context.ProductId);

        var commit = _store.Commit(context.ToCommitContext(), draft =>
        {
            draft.Roles.Add(role);

            return MutationOutcome.Changed(new AuditEntry("role.created", nameof(Role), roleId, NewValue: role.Name));
        });

        return commit.Succeeded
            ? OperationResult<RoleResponse>.Success(new RoleResponse(role.RoleId, role.Name, role.ProductId, []))
            : OperationResult<RoleResponse>.From(commit);
    }
}
