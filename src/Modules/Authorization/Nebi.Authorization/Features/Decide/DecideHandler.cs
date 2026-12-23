using Nebi.Authorization.Common.Errors;


namespace Nebi.Authorization.Features.Decide;

/// <summary>
/// The evaluation: User -&gt; Group -&gt; Role -&gt; Permission, in one organization and one
/// product, with a scope check when the permission carries a dimension.
/// </summary>
/// <remarks>
/// <para>
/// Deny is the default. Every step below either establishes a fact or ends the evaluation, and
/// the only path to Allow is through all of them.
/// </para>
/// <para>
/// The ordering follows section 5.2 of the central authorization developer package, with the
/// identity and context checks that the package performs before its engine runs folded in at the
/// front, because here they are part of the same call. This is the engine that was previously in
/// the mock service, unchanged in behaviour: the reason codes, the ordering and the scope rules
/// are all the same, and the existing tests continue to assert them.
/// </para>
/// </remarks>
internal sealed class DecideHandler
{
    private readonly IAccessConfigurationReadPort _readPort;

    public DecideHandler(IAccessConfigurationReadPort readPort)
    {
        _readPort = readPort;
    }

    public AuthorizationDecisionResult Handle(AuthorizationDecisionInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        // One snapshot for the whole decision. A commit that lands while this runs is either
        // entirely before it or entirely after it.
        var snapshot = _readPort.GetSnapshot();

        var contextFailure = ResolveContext(snapshot, input.UserId, input.OrganizationId, input.ProductId);
        if (contextFailure is not null)
        {
            return AuthorizationDecisionResult.Deny(contextFailure);
        }

        // 4. The permission exists, is active, and belongs to this product.
        var permission = snapshot.FindPermission(input.PermissionKey);
        if (permission is null || permission.Status != EntityStatus.Active)
        {
            return AuthorizationDecisionResult.Deny(DecisionReasonCodes.UnknownPermission);
        }

        if (!ScopeEvaluator.Matches(permission.ProductId, input.ProductId))
        {
            // The key is real but belongs elsewhere. Honouring it here would let a permission
            // granted in one product be spent in another.
            return AuthorizationDecisionResult.Deny(DecisionReasonCodes.PermissionProductMismatch);
        }

        // 5 to 7. Group memberships in this exact organization and product, the roles those
        // groups hold, and the permissions those roles carry.
        var carryingGrants = snapshot
            .GetGrants(input.UserId, input.OrganizationId, input.ProductId)
            .Where(grant => grant.PermissionKeys.Contains(input.PermissionKey))
            .ToArray();

        if (carryingGrants.Length == 0)
        {
            return AuthorizationDecisionResult.Deny(DecisionReasonCodes.NoGrant);
        }

        // 8. Scope, when the permission declares a dimension.
        return permission.TargetDimension == ScopeDimension.None
            ? AuthorizationDecisionResult.Allow(ScopeEvaluator.Ids(carryingGrants))
            : ScopeEvaluator.Evaluate(snapshot, input, permission, carryingGrants);
    }

    /// <summary>
    /// Steps 1 to 3: the user, the organization and the product. Shared with the effective
    /// permissions read, which has to answer the same questions in the same order.
    /// </summary>
    internal static string? ResolveContext(
        IAccessConfigurationSnapshot snapshot,
        string userId,
        string organizationId,
        string productId)
    {
        var user = snapshot.FindUser(userId);
        if (user is null)
        {
            return DecisionReasonCodes.UnknownUser;
        }

        if (user.Status != EntityStatus.Active)
        {
            // Checked before grants on purpose: a disabled user who still holds a complete grant
            // must be refused, not evaluated.
            return DecisionReasonCodes.UserDisabled;
        }

        var organization = snapshot.FindOrganization(organizationId);
        if (organization is null)
        {
            return DecisionReasonCodes.UnknownOrganization;
        }

        if (organization.Status != EntityStatus.Active)
        {
            return DecisionReasonCodes.OrganizationDisabled;
        }

        if (!snapshot.IsActiveMember(userId, organizationId))
        {
            // The proxy checked a token claim, which proves what the identity provider asserted.
            // This is the record that proves it is still true.
            return DecisionReasonCodes.OrganizationNotAMember;
        }

        var product = snapshot.FindProduct(productId);
        if (product is null)
        {
            return DecisionReasonCodes.UnknownProduct;
        }

        if (product.Status != EntityStatus.Active)
        {
            return DecisionReasonCodes.ProductInactive;
        }

        // 3b. The product is enabled for THIS organization. Registering a product in the catalog
        // does not hand it to anyone: availability is granted per organization by a platform
        // administrator, and a complete group, role and permission chain in a product the
        // organization was never given must still be refused.
        //
        // Disabling an organization's product therefore denies immediately and deletes nothing,
        // so re-enabling restores exactly the access that was configured before.
        if (!snapshot.IsProductEnabledForOrganization(organizationId, productId))
        {
            return DecisionReasonCodes.ProductNotEnabledForOrganization;
        }

        return null;
    }
}
