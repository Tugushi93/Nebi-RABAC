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

        if (existing is null || !RoleBelongsToContext(existing, context))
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
            ? OperationResult<RoleResponse>.Success(Describe(updated, view.GetRolePermissions(roleId)))
            : OperationResult<RoleResponse>.From(commit);
    }

    /// <summary>
    /// True only when the role belongs to BOTH the organization and the product in context.
    /// </summary>
    /// <remarks>
    /// The organization half is the tenant boundary for roles. Every role lookup goes through
    /// here, so a role of another organization is answered "not found" exactly as a role of
    /// another product is: the caller learns nothing about it, and cannot read, rename, delete or
    /// re-permission it.
    /// </remarks>
    internal static bool RoleBelongsToContext(Role role, AccessContext context)
        => Same(role.ProductId, context.ProductId) && Same(role.OrganizationId, context.OrganizationId);

    /// <summary>The role as the API presents it, with its owner and provenance.</summary>
    internal static RoleResponse Describe(Role role, IReadOnlyList<string> permissionKeys)
        => new(
            role.RoleId,
            role.Name,
            role.ProductId,
            permissionKeys,
            role.OrganizationId,
            role.RoleType.ToString(),
            role.TemplateRoleId);

    internal static bool Same(string? left, string? right)
        => left is not null && right is not null && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
