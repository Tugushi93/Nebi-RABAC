using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Tikito.Core.Application;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Roles;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Roles.CreateRole;

/// <summary>Creates a Custom Tikito role, optionally with an initial permission set.</summary>
public sealed class CreateRoleHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public CreateRoleHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<RoleResponse> Handle(TikitoRequestContext context, CreateRoleCommand command)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(command);

        var guard = _guard.Require(context, AdministrativePermissions.RoleManage);
        if (!guard.Succeeded)
        {
            return OperationResult<RoleResponse>.From(guard);
        }

        if (CreateRoleValidator.Validate(command) is { } invalid)
        {
            return OperationResult<RoleResponse>.Invalid(invalid);
        }

        var view = guard.Value!;
        var roleId = string.IsNullOrWhiteSpace(command.RoleId)
            ? "role-" + Guid.NewGuid().ToString("n")[..12]
            : command.RoleId.Trim();

        if (view.FindRole(roleId) is not null)
        {
            return OperationResult<RoleResponse>.Conflict($"A role with identifier {roleId} already exists.");
        }

        // A role belongs to exactly one organization and one product. The product comes from the
        // route and the organization from the context, never from the body: the guard has already
        // decided the actor may act here, so there is nowhere else this role could legitimately
        // be created.
        var role = new Role(roleId, command.Name.Trim(), context.ProductId, context.OrganizationId, RoleType.Custom);

        // A name is unique within its own organization and product. The same name in another
        // organization is a different role and none of this one business.
        if (view.GetRoles(context.ProductId, context.OrganizationId)
                .Any(existing => Identifiers.Same(existing.Name, role.Name)))
        {
            return OperationResult<RoleResponse>.Conflict(
                $"A role named '{role.Name}' already exists in {context.ProductId} for organization " +
                $"{context.OrganizationId}.");
        }

        // Optional initial permissions, validated against the Tikito catalogue before anything is
        // written. Nothing here can mint a key: an unknown one is refused.
        var initial = new List<RolePermission>();

        foreach (var key in (command.PermissionKeys ?? []).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var permission = view.FindPermission(key);

            if (permission is null || permission.Status != EntityStatus.Active)
            {
                return OperationResult<RoleResponse>.Invalid(
                    $"Permission {key} is not an active permission of any product catalog.");
            }

            if (!Identifiers.Same(permission.ProductId, context.ProductId))
            {
                return OperationResult<RoleResponse>.Invalid(
                    $"Permission {key} belongs to product {permission.ProductId}, " +
                    $"but the role belongs to product {context.ProductId}.");
            }

            initial.Add(new RolePermission(roleId, permission.PermissionKey));
        }

        var commit = _store.Commit(context.ToCommitContext(), draft =>
        {
            draft.Roles.Add(role);
            draft.RolePermissions.AddRange(initial);

            return MutationOutcome.Changed(new AuditEntry("role.created", nameof(Role), roleId, NewValue: role.Name));
        });

        return commit.Succeeded
            ? OperationResult<RoleResponse>.Success(
                RoleResponse.Describe(role, [.. initial.Select(link => link.PermissionKey)]))
            : OperationResult<RoleResponse>.From(commit);
    }
}
