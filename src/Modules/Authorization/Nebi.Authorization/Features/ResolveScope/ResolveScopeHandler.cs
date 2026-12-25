using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;

namespace Nebi.Authorization.Features.ResolveScope;

/// <summary>
/// The reach a user may exercise one permission over, for a product that has to filter a
/// collection.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="DecideHandler"/> answers "this one target, yes or no". A listing endpoint cannot
/// ask that per row, so this answers the question it actually has: which rows may this caller
/// see. The gates, the assignments and the permission check are the same code; what differs is
/// the last step, which collects the configured reach instead of testing a target against it.
/// </para>
/// <para>
/// <b>Same-assignment invariant.</b> Only rows of assignments that carry the permission are
/// collected. A reach belonging to an assignment that carries a different key describes a
/// different role, and merging it here would let a listing show what the per-row decision
/// refuses.
/// </para>
/// <para>
/// <b>Nothing is widened.</b> A permission with no reach configured is refused, not answered
/// with the whole organization. A Brand row is collected only while the brand is available in
/// this product; a Person or DirectoryGroup row only while it names something in this
/// organization. The product receives identifiers, never resources: applying them is its job.
/// </para>
/// </remarks>
internal sealed class ResolveScopeHandler
{
    private readonly IAccessConfigurationReadPort _readPort;

    public ResolveScopeHandler(IAccessConfigurationReadPort readPort)
    {
        _readPort = readPort;
    }

    public ScopeResolutionResult Handle(ScopeResolutionInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var snapshot = _readPort.GetSnapshot();

        var contextFailure = DecideHandler.ResolveContext(snapshot, input.UserId, input.OrganizationId, input.ProductId);
        if (contextFailure is not null)
        {
            return ScopeResolutionResult.Deny(contextFailure);
        }

        var permission = snapshot.FindPermission(input.PermissionKey);
        if (permission is null || permission.Status != EntityStatus.Active)
        {
            return ScopeResolutionResult.Deny(DecisionReasonCodes.UnknownPermission);
        }

        if (!ScopeEvaluator.Matches(permission.ProductId, input.ProductId))
        {
            return ScopeResolutionResult.Deny(DecisionReasonCodes.PermissionProductMismatch);
        }

        var carrying = snapshot
            .GetAssignments(input.UserId, input.OrganizationId, input.ProductId)
            .Where(assignment => assignment.PermissionKeys.Contains(input.PermissionKey))
            .ToArray();

        if (carrying.Length == 0)
        {
            return ScopeResolutionResult.Deny(DecisionReasonCodes.NoGrant);
        }

        if (permission.TargetDimension == ScopeDimension.None)
        {
            // Nothing to narrow: the permission is exercised over the collection as a whole.
            return ScopeResolutionResult.Allow(
                new ResolvedScope(permission.TargetDimension.ToString(), ResolvedScopeKinds.Unscoped, [], [], false, [], false),
                ScopeEvaluator.Ids(carrying));
        }

        return permission.TargetDimension == ScopeDimension.Person
            ? ResolvePersons(snapshot, input, carrying)
            : ResolveBrands(snapshot, input, carrying);
    }

    private static ScopeResolutionResult ResolvePersons(
        IAccessConfigurationSnapshot snapshot,
        ScopeResolutionInput input,
        IReadOnlyList<AuthorizationAssignment> carrying)
    {
        var persons = new SortedSet<string>(StringComparer.Ordinal);
        var groups = new SortedSet<string>(StringComparer.Ordinal);
        var everyone = false;
        var contributing = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var assignment in carrying)
        {
            foreach (var row in assignment.Scopes.Where(row => ScopeKinds.DimensionOf(row.Kind) == ScopeDimension.Person))
            {
                contributing.Add(assignment.AssignmentId);

                switch (row.Kind)
                {
                    case ScopeKind.Person:
                        // Only a record that exists in this organization. A row naming nobody,
                        // or somebody elsewhere, reaches nothing in a decision and is listed as
                        // nothing here.
                        if (row.Value is { Length: > 0 } &&
                            snapshot.FindEmployee(row.Value) is { } employee &&
                            ScopeEvaluator.Matches(employee.OrganizationId, input.OrganizationId))
                        {
                            persons.Add(employee.EmployeeId);
                        }

                        break;

                    case ScopeKind.DirectoryGroup:
                        // Only a group of this organization. The store refuses a row naming another
                        // organization's group; it is refused here again rather than listed.
                        if (row.Value is { Length: > 0 } &&
                            snapshot.FindDirectoryGroup(row.Value) is { } group &&
                            ScopeEvaluator.Matches(group.OrganizationId, input.OrganizationId))
                        {
                            groups.Add(row.Value);
                        }

                        break;

                    case ScopeKind.Self:
                        // The caller's own records in this organization, resolved through the
                        // authoritative user link; a caller with no record contributes nothing.
                        foreach (var own in snapshot.FindEmployeesOfUser(input.UserId, input.OrganizationId))
                        {
                            persons.Add(own.EmployeeId);
                        }

                        break;

                    case ScopeKind.EveryoneInOrganization:
                        everyone = true;
                        break;
                }
            }
        }

        if (contributing.Count == 0)
        {
            return ScopeResolutionResult.Deny(DecisionReasonCodes.NoScopeRow, ScopeEvaluator.Ids(carrying));
        }

        // Everyone subsumes every narrower row; the narrower rows are still reported so an
        // administrator reading the answer can see what was configured.
        var kind = everyone ? ResolvedScopeKinds.Unrestricted : ResolvedScopeKinds.Restricted;

        return ScopeResolutionResult.Allow(
            new ResolvedScope(nameof(ScopeDimension.Person), kind, [.. persons], [.. groups], everyone, [], false),
            [.. contributing]);
    }

    private static ScopeResolutionResult ResolveBrands(
        IAccessConfigurationSnapshot snapshot,
        ScopeResolutionInput input,
        IReadOnlyList<AuthorizationAssignment> carrying)
    {
        var brands = new SortedSet<string>(StringComparer.Ordinal);
        var all = false;
        var contributing = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var assignment in carrying)
        {
            foreach (var row in assignment.Scopes.Where(row => ScopeKinds.DimensionOf(row.Kind) == ScopeDimension.Brand))
            {
                contributing.Add(assignment.AssignmentId);

                switch (row.Kind)
                {
                    case ScopeKind.Brand:
                        // A brand that is disabled, or not enabled for this product here, is
                        // excluded exactly as a decision on it would be refused.
                        if (row.Value is { Length: > 0 } &&
                            snapshot.IsBrandAvailable(input.OrganizationId, input.ProductId, row.Value))
                        {
                            brands.Add(row.Value);
                        }

                        break;

                    case ScopeKind.AllBrandsOfOrganization:
                        all = true;
                        break;
                }
            }
        }

        if (contributing.Count == 0)
        {
            return ScopeResolutionResult.Deny(DecisionReasonCodes.NoScopeRow, ScopeEvaluator.Ids(carrying));
        }

        if (all)
        {
            // The wildcard, spelled out as of now: the brands currently available in this product.
            // A brand created or enabled later is in reach the next time anybody asks.
            foreach (var brandId in snapshot.GetAvailableBrandIds(input.OrganizationId, input.ProductId))
            {
                brands.Add(brandId);
            }
        }

        // Unrestricted means "every eligible brand", and the list says which those are. When the
        // wildcard reaches no eligible brand at all, the reach is reported as Restricted over
        // nothing: an empty set of eligible brands must never read as access to every brand, not
        // even by a product that looks at the kind alone. The flag still shows what is configured.
        var kind = all && brands.Count > 0 ? ResolvedScopeKinds.Unrestricted : ResolvedScopeKinds.Restricted;

        return ScopeResolutionResult.Allow(
            new ResolvedScope(nameof(ScopeDimension.Brand), kind, [], [], false, [.. brands], all),
            [.. contributing]);
    }
}
