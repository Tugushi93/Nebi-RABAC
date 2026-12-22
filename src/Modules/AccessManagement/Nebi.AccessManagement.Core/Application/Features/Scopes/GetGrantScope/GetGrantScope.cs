using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.Application.Features.Groups.UpdateGroup;
using Nebi.AccessManagement.Core.Domain.Entities;

namespace Nebi.AccessManagement.Core.Application.Features.Scopes.GetGrantScope;

internal sealed class GetGrantScopeHandler
{
    private readonly AccessContextGuard _guard;

    public GetGrantScopeHandler(AccessContextGuard guard) => _guard = guard;

    public OperationResult<GrantScopeResponse> Handle(AccessContext context, string grantId)
    {
        var guard = _guard.Require(context, AdministrativePermissions.DirectoryRead);
        if (!guard.Succeeded)
        {
            return OperationResult<GrantScopeResponse>.From(guard);
        }

        var view = guard.Value!;
        var grant = view.FindGrant(grantId);
        var group = grant is null ? null : view.FindGroup(grant.GroupId);

        if (grant is null || group is null || !UpdateGroupHandler.GroupBelongsToContext(group, context))
        {
            return OperationResult<GrantScopeResponse>.NotFound("Grant", grantId);
        }

        var scopes = view.GetGrantScopes(grantId)
            .Select(scope => new ScopeRowResponse(scope.ScopeId, scope.Kind.ToString(), scope.Value))
            .OrderBy(scope => scope.ScopeId, StringComparer.Ordinal)
            .ToArray();

        return OperationResult<GrantScopeResponse>.Success(
            new GrantScopeResponse(grant.GrantId, grant.GroupId, grant.RoleId, scopes));
    }
}
