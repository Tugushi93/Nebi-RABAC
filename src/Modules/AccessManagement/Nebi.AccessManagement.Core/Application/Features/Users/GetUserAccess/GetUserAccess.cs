using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.Domain.Entities;

namespace Nebi.AccessManagement.Core.Application.Features.Users.GetUserAccess;

/// <summary>
/// What one user effectively holds in this product and organization.
/// </summary>
/// <remarks>
/// <para>
/// This resolves the grants from the same published configuration a decision would read, so what
/// an administrator sees here is what the engine will act on. It deliberately does not call the
/// Authorization module: the control plane answering a configuration question through the data
/// plane would make an administrative screen depend on the request path that serves product
/// traffic.
/// </para>
/// <para>
/// It is a read for humans. Scope is shown as text, and a scope-bearing key being listed says
/// the user holds it, not that a given employee or brand is within reach.
/// </para>
/// </remarks>
internal sealed class GetUserAccessHandler
{
    private readonly AccessContextGuard _guard;

    public GetUserAccessHandler(AccessContextGuard guard) => _guard = guard;

    public OperationResult<UserAccessResponse> Handle(AccessContext context, string userId)
    {
        var guard = _guard.Require(context, AdministrativePermissions.DirectoryRead);
        if (!guard.Succeeded)
        {
            return OperationResult<UserAccessResponse>.From(guard);
        }

        var view = guard.Value!;
        var user = view.FindUser(userId);

        if (user is null)
        {
            return OperationResult<UserAccessResponse>.NotFound("User", userId);
        }

        var reason = DescribeContext(view, user, context);
        var grants = view.GetGrants(userId, context.OrganizationId, context.ProductId);

        var keys = grants
            .SelectMany(grant => grant.PermissionKeys)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToArray();

        var grantViews = grants
            .Select(grant => new UserGrantResponse(
                grant.GrantId,
                grant.GroupId,
                grant.GroupName,
                grant.RoleId,
                grant.RoleName,
                [.. grant.PermissionKeys.OrderBy(key => key, StringComparer.Ordinal)],
                [.. grant.Scopes.Select(Describe)]))
            .OrderBy(grant => grant.GrantId, StringComparer.Ordinal)
            .ToArray();

        return OperationResult<UserAccessResponse>.Success(new UserAccessResponse(
            user.UserId, context.ProductId, context.OrganizationId, reason, keys, grantViews));
    }

    /// <summary>
    /// Why the user has nothing, when they have nothing. An empty list is ambiguous on its own:
    /// a disabled user and a user with no groups look identical without this.
    /// </summary>
    private static string DescribeContext(PublicContracts.AccessConfigurationView view, User user, AccessContext context)
    {
        if (user.Status != EntityStatus.Active)
        {
            return "user_disabled";
        }

        return view.IsActiveMember(user.UserId, context.OrganizationId)
            ? "active"
            : "organization_not_a_member";
    }

    private static string Describe(ScopeAssignment scope)
        => ScopeKinds.RequiresValue(scope.Kind) ? scope.Kind + ":" + scope.Value : scope.Kind.ToString();
}
