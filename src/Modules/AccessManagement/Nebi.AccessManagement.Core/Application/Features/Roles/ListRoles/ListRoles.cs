using Nebi.AccessManagement.Core.Application.Features.Roles.UpdateRole;
using Nebi.AccessManagement.Core.Domain.Ports;
namespace Nebi.AccessManagement.Core.Application.Features.Roles.ListRoles;

internal sealed class ListRolesHandler
{
    private readonly AccessContextGuard _guard;

    public ListRolesHandler(AccessContextGuard guard) => _guard = guard;

    public OperationResult<IReadOnlyList<RoleResponse>> Handle(AccessContext context)
    {
        var guard = _guard.Require(context, AdministrativePermissions.DirectoryRead);
        if (!guard.Succeeded)
        {
            return OperationResult<IReadOnlyList<RoleResponse>>.From(guard);
        }

        var view = guard.Value!;

        // Only the roles of the product AND organization in context. A role of another product
        // or another organization is not visible here at all, which is what keeps one
        // administrator from discovering — or editing — the shape of another tenant.
        var roles = view
            .GetRoles(context.ProductId, context.OrganizationId)
            .OrderBy(role => role.RoleId, StringComparer.Ordinal)
            .Select(role => UpdateRoleHandler.Describe(role, view.GetRolePermissions(role.RoleId)))
            .ToArray();

        return OperationResult<IReadOnlyList<RoleResponse>>.Success(roles);
    }
}
