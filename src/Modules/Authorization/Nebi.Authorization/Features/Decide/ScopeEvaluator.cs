using Nebi.Authorization.Common.Errors;


namespace Nebi.Authorization.Features.Decide;

/// <summary>
/// Decides whether a target falls inside the reach of the grants that carry a permission.
/// </summary>
/// <remarks>
/// Only grants that carry the permission may contribute scope. A scope row on an unrelated grant
/// describes the reach of a different role, and combining the two would invent a permission
/// nobody was given: "can update employees" from one grant plus "reaches the IT department" from
/// another is not "can update IT employees".
/// </remarks>
internal static class ScopeEvaluator
{
    public static AuthorizationDecisionResult Evaluate(
        IAccessConfigurationSnapshot snapshot,
        AuthorizationDecisionInput input,
        AuthorizationPermission permission,
        IReadOnlyList<AuthorizationGrant> carryingGrants)
    {
        if (string.IsNullOrWhiteSpace(input.TargetId))
        {
            return AuthorizationDecisionResult.Deny(DecisionReasonCodes.TargetMissing, Ids(carryingGrants));
        }

        // The proxy sends the dimension it read from the manifest. If the two disagree, the
        // target the permission needs was not the one supplied.
        if (!string.IsNullOrWhiteSpace(input.TargetType) &&
            !Matches(input.TargetType, permission.TargetDimension.ToString()))
        {
            return AuthorizationDecisionResult.Deny(DecisionReasonCodes.TargetMissing, Ids(carryingGrants));
        }

        var target = ResolveTarget(snapshot, permission.TargetDimension, input.TargetId);
        if (target is null)
        {
            return AuthorizationDecisionResult.Deny(DecisionReasonCodes.TargetMissing, Ids(carryingGrants));
        }

        // A target belonging to another organization is out of reach regardless of scope rows.
        // Without this, a row naming a person by identifier would reach across organizations.
        if (!Matches(target.OrganizationId, input.OrganizationId))
        {
            return AuthorizationDecisionResult.Deny(DecisionReasonCodes.TargetOutsideScope, Ids(carryingGrants));
        }

        var consideredRows = 0;

        foreach (var grant in carryingGrants)
        {
            foreach (var scope in grant.Scopes)
            {
                if (ScopeKinds.DimensionOf(scope.Kind) != permission.TargetDimension)
                {
                    continue;
                }

                consideredRows++;

                if (Reaches(snapshot, scope, grant, target, input))
                {
                    return AuthorizationDecisionResult.Allow(grant.GrantId);
                }
            }
        }

        // The permission is held but no reach was ever configured for it, which is a different
        // mistake from a target that simply falls outside a configured reach.
        return consideredRows == 0
            ? AuthorizationDecisionResult.Deny(DecisionReasonCodes.NoScopeRow, Ids(carryingGrants))
            : AuthorizationDecisionResult.Deny(DecisionReasonCodes.TargetOutsideScope, Ids(carryingGrants));
    }

    private static ScopeTarget? ResolveTarget(
        IAccessConfigurationSnapshot snapshot,
        ScopeDimension dimension,
        string targetId) => dimension switch
    {
        ScopeDimension.Person => snapshot.FindEmployee(targetId) is { } employee
            ? new ScopeTarget(employee.OrganizationId, employee)
            : null,
        ScopeDimension.Brand => snapshot.FindBrand(targetId) is { } brand
            ? new ScopeTarget(brand.OrganizationId, Brand: brand)
            : null,
        _ => null
    };

    /// <summary>
    /// Whether one scope row puts the target in reach.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="ScopeKind.DirectoryGroup"/> is one membership lookup. It is also the whole of
    /// the organizational-structure story: an ad-hoc group, a single unit, and a unit together
    /// with everything beneath it are all expressed by naming a different prepared group. The
    /// directory decided which employees each of those contains; this never walks a hierarchy,
    /// so it cannot disagree with the directory about the shape of one.
    /// </para>
    /// <para>
    /// <see cref="ScopeKind.HolderGroup"/> is the same lookup asked from the other end: the
    /// groups the caller is in, intersected with the groups the target is in. It needs the
    /// caller's own employee record, so a caller with no linked employee reaches nobody.
    /// </para>
    /// </remarks>
    private static bool Reaches(
        IAccessConfigurationSnapshot snapshot,
        AuthorizationScopeRow scope,
        AuthorizationGrant grant,
        ScopeTarget target,
        AuthorizationDecisionInput input) => scope.Kind switch
    {
        ScopeKind.Person => target.Employee is { } person && Matches(person.EmployeeId, scope.Value),

        ScopeKind.DirectoryGroup => target.Employee is { } person &&
                                    scope.Value is { Length: > 0 } &&
                                    snapshot.IsDirectoryGroupMember(scope.Value, person.EmployeeId),

        ScopeKind.EveryoneInOrganization => Matches(target.OrganizationId, grant.OrganizationId),

        ScopeKind.Self => target.Employee is { UserId: not null } person && Matches(person.UserId, input.UserId),

        ScopeKind.Brand => target.Brand is { } brand && Matches(brand.BrandId, scope.Value),

        ScopeKind.AllBrandsOfOrganization => target.Brand is not null && Matches(target.OrganizationId, grant.OrganizationId),

        ScopeKind.HolderGroup => SharesDirectoryGroup(snapshot, scope, target, input),

        _ => false
    };

    /// <summary>
    /// True when the caller and the target are published in at least one of the same Directory
    /// Groups.
    /// </summary>
    /// <remarks>
    /// Only the <c>my_units</c> selector is defined. An unrecognised one reaches nothing rather
    /// than reaching everything; administrative validation refuses to store one at all, so this
    /// is the second of two closed doors.
    /// </remarks>
    private static bool SharesDirectoryGroup(
        IAccessConfigurationSnapshot snapshot,
        AuthorizationScopeRow scope,
        ScopeTarget target,
        AuthorizationDecisionInput input)
    {
        if (!Matches(scope.Value, HolderGroupSelectors.MyUnits) || target.Employee is not { } person)
        {
            return false;
        }

        if (snapshot.FindEmployeeByUserId(input.UserId) is not { } holder)
        {
            // The caller has no employee record, so they are in no unit and share none.
            return false;
        }

        foreach (var directoryGroupId in snapshot.GetDirectoryGroupsOfEmployee(holder.EmployeeId))
        {
            if (snapshot.IsDirectoryGroupMember(directoryGroupId, person.EmployeeId))
            {
                return true;
            }
        }

        return false;
    }

    internal static string[] Ids(IReadOnlyList<AuthorizationGrant> grants)
        => [.. grants.Select(grant => grant.GrantId)];

    internal static bool Matches(string? left, string? right)
        => left is not null && right is not null && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    /// <summary>The resolved target, whatever dimension it came from.</summary>
    private sealed record ScopeTarget(
        string OrganizationId,
        AuthorizationEmployee? Employee = null,
        AuthorizationBrand? Brand = null);
}
