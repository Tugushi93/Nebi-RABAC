using Nebi.Authorization.Common.Errors;


namespace Nebi.Authorization.Features.Decide;

/// <summary>
/// Decides whether a target falls inside the reach of the assignments that carry a permission.
/// </summary>
/// <remarks>
/// Only assignments that carry the permission may contribute scope. A scope row on an unrelated assignment
/// describes the reach of a different role, and combining the two would invent a permission
/// nobody was given: "can update employees" from one assignment plus "reaches the IT department" from
/// another is not "can update IT employees".
/// </remarks>
internal static class ScopeEvaluator
{
    public static AuthorizationDecisionResult Evaluate(
        IAccessConfigurationSnapshot snapshot,
        AuthorizationDecisionInput input,
        AuthorizationPermission permission,
        IReadOnlyList<AuthorizationAssignment> carryingAssignments)
    {
        if (string.IsNullOrWhiteSpace(input.TargetId))
        {
            return AuthorizationDecisionResult.Deny(DecisionReasonCodes.TargetMissing, Ids(carryingAssignments));
        }

        // The proxy sends the dimension it read from the manifest. If the two disagree, the
        // target the permission needs was not the one supplied.
        if (!string.IsNullOrWhiteSpace(input.TargetType) &&
            !Matches(input.TargetType, permission.TargetDimension.ToString()))
        {
            return AuthorizationDecisionResult.Deny(DecisionReasonCodes.TargetMissing, Ids(carryingAssignments));
        }

        var target = ResolveTarget(snapshot, permission.TargetDimension, input.TargetId);
        if (target is null)
        {
            return AuthorizationDecisionResult.Deny(DecisionReasonCodes.TargetMissing, Ids(carryingAssignments));
        }

        // A target belonging to another organization is out of reach regardless of scope rows.
        // Without this, a row naming a person by identifier would reach across organizations.
        if (!Matches(target.OrganizationId, input.OrganizationId))
        {
            return AuthorizationDecisionResult.Deny(DecisionReasonCodes.TargetOutsideScope, Ids(carryingAssignments));
        }

        // A brand is a target only while it is available: active itself, and enabled for this
        // product in this organization. A disabled brand, or one the product was never given, is
        // unreachable through every row — AllBrandsOfOrganization included, because that row is
        // a wildcard over the brands the organization currently has in this product.
        if (target.Brand is { } brand && !snapshot.IsBrandAvailable(input.OrganizationId, input.ProductId, brand.BrandId))
        {
            return AuthorizationDecisionResult.Deny(DecisionReasonCodes.TargetUnavailable, Ids(carryingAssignments));
        }

        var consideredRows = 0;
        var reaching = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var assignment in carryingAssignments)
        {
            foreach (var scope in assignment.Scopes)
            {
                if (ScopeKinds.DimensionOf(scope.Kind) != permission.TargetDimension)
                {
                    continue;
                }

                consideredRows++;

                if (Reaches(snapshot, scope, assignment, target, input))
                {
                    // Every assignment that reaches is named, in one fixed order, so the
                    // provenance of an Allow never depends on the order rows were configured in.
                    reaching.Add(assignment.AssignmentId);
                    break;
                }
            }
        }

        if (reaching.Count > 0)
        {
            return AuthorizationDecisionResult.Allow([.. reaching]);
        }

        // The permission is held but no reach was ever configured for it, which is a different
        // mistake from a target that simply falls outside a configured reach.
        return consideredRows == 0
            ? AuthorizationDecisionResult.Deny(DecisionReasonCodes.NoScopeRow, Ids(carryingAssignments))
            : AuthorizationDecisionResult.Deny(DecisionReasonCodes.TargetOutsideScope, Ids(carryingAssignments));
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
    /// </remarks>
    private static bool Reaches(
        IAccessConfigurationSnapshot snapshot,
        AuthorizationScopeRow scope,
        AuthorizationAssignment assignment,
        ScopeTarget target,
        AuthorizationDecisionInput input) => scope.Kind switch
    {
        ScopeKind.Person => target.Employee is { } person && Matches(person.EmployeeId, scope.Value),

        ScopeKind.DirectoryGroup => target.Employee is { } person &&
                                    scope.Value is { Length: > 0 } &&
                                    snapshot.IsDirectoryGroupMember(scope.Value, person.EmployeeId),

        ScopeKind.EveryoneInOrganization => Matches(target.OrganizationId, assignment.OrganizationId),

        ScopeKind.Self => target.Employee is { UserId: not null } person && Matches(person.UserId, input.UserId),

        ScopeKind.Brand => target.Brand is { } brand && Matches(brand.BrandId, scope.Value),

        ScopeKind.AllBrandsOfOrganization => target.Brand is not null && Matches(target.OrganizationId, assignment.OrganizationId),

        _ => false
    };

    /// <summary>
    /// Whether one assignment has a reach configured that could ever put a target of this
    /// dimension within it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// No target is resolved and nothing is enumerated. This answers the only scope question an
    /// administrative summary can answer without walking every employee or brand in the
    /// organization: <em>is a reach configured at all</em>. Whether a particular target is inside
    /// it remains <see cref="Evaluate"/>'s answer, per target.
    /// </para>
    /// <para>
    /// Only rows on the assignment that carries the permission are consulted, which is the
    /// same-assignment invariant applied to the summary: a reach belonging to a different
    /// assignment describes a different role and must never make this permission look usable.
    /// </para>
    /// <para>
    /// A row naming something that no longer exists resolves to nothing, so it is not counted.
    /// Treating it as a reach would report unrestricted access on the strength of a dangling
    /// reference, which is the most dangerous way for this summary to be wrong.
    /// </para>
    /// </remarks>
    internal static bool HasApplicableScope(
        IAccessConfigurationSnapshot snapshot,
        AuthorizationAssignment assignment,
        ScopeDimension dimension)
        => assignment.Scopes.Any(row =>
            ScopeKinds.DimensionOf(row.Kind) == dimension && Resolves(snapshot, row));

    /// <summary>
    /// Whether a row's target reference still names something.
    /// </summary>
    /// <remarks>
    /// The kinds that take no value take their meaning from the asker and the assignment, so
    /// there is nothing to dangle: they always resolve. <see cref="ScopeKind.Self"/> is one of
    /// them — a caller with no employee record reaches nobody through it, but that is a property
    /// of the caller rather than a broken row, and the decision reports it per target.
    /// </remarks>
    private static bool Resolves(IAccessConfigurationSnapshot snapshot, AuthorizationScopeRow row) => row.Kind switch
    {
        ScopeKind.Person => row.Value is { Length: > 0 } && snapshot.FindEmployee(row.Value) is not null,
        ScopeKind.DirectoryGroup => row.Value is { Length: > 0 } && snapshot.DirectoryGroupExists(row.Value),
        ScopeKind.Brand => row.Value is { Length: > 0 } && snapshot.FindBrand(row.Value) is not null,
        _ => true
    };

    /// <summary>The assignment identifiers in one fixed order, so provenance never depends on configuration order.</summary>
    internal static string[] Ids(IReadOnlyList<AuthorizationAssignment> assignments)
        => [.. assignments.Select(assignment => assignment.AssignmentId).OrderBy(id => id, StringComparer.Ordinal)];

    internal static bool Matches(string? left, string? right)
        => left is not null && right is not null && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    /// <summary>The resolved target, whatever dimension it came from.</summary>
    private sealed record ScopeTarget(
        string OrganizationId,
        AuthorizationEmployee? Employee = null,
        AuthorizationBrand? Brand = null);
}
