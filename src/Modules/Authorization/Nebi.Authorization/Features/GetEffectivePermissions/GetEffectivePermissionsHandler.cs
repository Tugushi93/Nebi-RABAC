using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;

namespace Nebi.Authorization.Features.GetEffectivePermissions;

/// <summary>
/// What a user effectively holds in one organization and product.
/// </summary>
/// <remarks>
/// <para>
/// This exists because the AccessManagement "get user access" screen needs it. It is a read for
/// humans, not an authorization check: a scope-bearing key listed here says the user holds the
/// key, not that any particular target is in reach. Only <c>Decide</c> answers that, and only
/// per target.
/// </para>
/// <para>
/// It resolves the same user, organization and product context as a decision, in the same order,
/// so a user who cannot act here at all gets the same reason rather than an empty list that looks
/// like "holds nothing".
/// </para>
/// </remarks>
internal sealed class GetEffectivePermissionsHandler
{
    private readonly IAccessConfigurationReadPort _readPort;

    public GetEffectivePermissionsHandler(IAccessConfigurationReadPort readPort)
    {
        _readPort = readPort;
    }

    public EffectivePermissionsResult Handle(EffectivePermissionsInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var snapshot = _readPort.GetSnapshot();

        var failure = DecideHandler.ResolveContext(snapshot, input.UserId, input.OrganizationId, input.ProductId);
        if (failure is not null)
        {
            return new EffectivePermissionsResult(failure, [], []);
        }

        var grants = snapshot.GetGrants(input.UserId, input.OrganizationId, input.ProductId);

        var keys = grants
            .SelectMany(grant => grant.PermissionKeys)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToArray();

        var summaries = grants
            .Select(grant => new EffectiveGrantSummary(
                grant.GrantId,
                grant.GroupId,
                grant.GroupName,
                grant.RoleId,
                grant.RoleName,
                [.. grant.PermissionKeys.OrderBy(key => key, StringComparer.Ordinal)],
                [.. grant.Scopes.Select(Describe)]))
            .OrderBy(grant => grant.GrantId, StringComparer.Ordinal)
            .ToArray();

        return new EffectivePermissionsResult(DecisionReasonCodes.Allowed, keys, summaries);
    }

    private static string Describe(AuthorizationScopeRow scope)
        => ScopeKinds.RequiresValue(scope.Kind) ? $"{scope.Kind}:{scope.Value}" : scope.Kind.ToString();
}
