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

        // Only the roles of the product in context. A role of another product is not visible
        // here at all, which is what keeps an administrator of one product from discovering the
        // shape of another.
        var roles = view
            .GetRoles(context.ProductId)
            .OrderBy(role => role.RoleId, StringComparer.Ordinal)
            .Select(role => new RoleResponse(role.RoleId, role.Name, role.ProductId, view.GetRolePermissions(role.RoleId)))
            .ToArray();

        return OperationResult<IReadOnlyList<RoleResponse>>.Success(roles);
    }
}
