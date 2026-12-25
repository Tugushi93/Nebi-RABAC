using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Tikito.Core.Application;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Roles;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Roles.GetRoles;

/// <summary>The Tikito roles of this organization.</summary>
public sealed class GetRolesHandler
{
    private readonly AccessContextGuard _guard;

    public GetRolesHandler(AccessContextGuard guard) => _guard = guard;

    public OperationResult<IReadOnlyList<RoleResponse>> Handle(TikitoRequestContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var guard = _guard.Require(context, AdministrativePermissions.DirectoryRead);
        if (!guard.Succeeded)
        {
            return OperationResult<IReadOnlyList<RoleResponse>>.From(guard);
        }

        var view = guard.Value!;

        // Only the roles of this product AND organization. A role of another product or another
        // organization is not visible here at all, which is what keeps one administrator from
        // discovering, or editing, the shape of another tenant.
        var roles = view
            .GetRoles(context.ProductId, context.OrganizationId)
            .OrderBy(role => role.RoleId, StringComparer.Ordinal)
            .Select(role => RoleResponse.Describe(role, view.GetRolePermissions(role.RoleId)))
            .ToArray();

        return OperationResult<IReadOnlyList<RoleResponse>>.Success(roles);
    }
}
