using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;

namespace Nebi.Authorization.Features.GetEffectivePermissions;

/// <summary>
/// What a user has configured in one organization and product, and what of it currently works.
/// </summary>
/// <remarks>
/// <para>
/// A read for humans, not an authorization check. It exists because the AccessManagement
/// "get user access" screen needs to answer two different questions that were previously
/// answered as one:
/// </para>
/// <list type="bullet">
/// <item>
/// <b>Configured</b> — what the configuration grants, reached through membership, group,
/// assignment and role. It survives a switched-off account, membership, organization or product,
/// because none of those deletes anything. It is what will come back when the switch goes back on.
/// </item>
/// <item>
/// <b>Effective</b> — what is usable right now: configured, surviving every context gate, still
/// in the catalog, and for a scope-bearing key, backed by a reach on an assignment that carries
/// it.
/// </item>
/// </list>
/// <para>
/// Both come from one snapshot, so the two lists are always consistent with each other and with
/// the assignments reported alongside them. Effective is always a subset of configured, by
/// construction: it is built by filtering configured.
/// </para>
/// <para>
/// <b>There is no second engine here.</b> The context gates are
/// <see cref="DecideHandler.ResolveContextDetail"/> — the same ordered policy, the same reason
/// codes, the same code — and the scope question is <see cref="ScopeEvaluator.HasApplicableScope"/>,
/// which lives beside the per-target evaluation it is the summary form of. Nothing about
/// <c>Decide</c> changes, and no permission is decided by calling it in a loop.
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

        // One snapshot for the whole response. Every list below describes the same configuration,
        // so configured, effective and the assignments cannot disagree with one another.
        var snapshot = _readPort.GetSnapshot();

        var context = DecideHandler.ResolveContextDetail(
            snapshot, input.UserId, input.OrganizationId, input.ProductId);

        // The configuration, read regardless of the context. This is the whole point of the
        // distinction: an administrator inspecting a switched-off membership is asking what the
        // person has, not what they can do this second.
        var assignments = snapshot.GetAssignments(input.UserId, input.OrganizationId, input.ProductId);

        var configured = assignments
            .SelectMany(assignment => assignment.PermissionKeys)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToArray();

        var effective = new List<string>(configured.Length);
        var ineffective = new List<IneffectivePermission>();

        if (context.FailureReason is { } contextFailure)
        {
            // One gate above the configuration is off, so nothing is usable and every configured
            // key is ineffective for the same reason. Reporting it per key as well as at the top
            // keeps the ineffective list self-contained: a caller never has to special-case it.
            ineffective.AddRange(configured.Select(key => new IneffectivePermission(key, contextFailure)));
        }
        else
        {
            foreach (var key in configured)
            {
                var reason = Ineffectiveness(snapshot, assignments, key);

                if (reason is null)
                {
                    effective.Add(key);
                }
                else
                {
                    ineffective.Add(new IneffectivePermission(key, reason));
                }
            }
        }

        var summaries = assignments
            .Select(assignment => new EffectiveAssignmentSummary(
                assignment.AssignmentId,
                assignment.GroupId,
                assignment.GroupName,
                assignment.RoleId,
                assignment.RoleName,
                [.. assignment.PermissionKeys.OrderBy(key => key, StringComparer.Ordinal)],
                [.. assignment.Scopes.Select(Describe)]))
            .OrderBy(assignment => assignment.AssignmentId, StringComparer.Ordinal)
            .ToArray();

        return new EffectivePermissionsResult(
            context.FailureReason ?? DecisionReasonCodes.Allowed,
            new AccessContextSummary(
                Name(context.UserStatus),
                Name(context.OrganizationStatus),
                context.MembershipStatus?.ToString(),
                Name(context.ProductStatus),
                context.IsProductSubscribed),
            configured,
            effective,
            ineffective,
            summaries);
    }

    /// <summary>
    /// Why one configured key is not currently usable, or <c>null</c> when it is.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Reached only once the context holds, so what is left are the two reasons that belong to
    /// the key rather than to the user: the catalog no longer offers it, or it needs a reach and
    /// has none.
    /// </para>
    /// <para>
    /// The scope question is asked only of assignments that <em>carry this key</em>. That is the
    /// same-assignment invariant: a reach on an assignment that carries something else describes
    /// a different role, and borrowing it here would report a permission as usable that the
    /// engine will refuse for every target.
    /// </para>
    /// </remarks>
    private static string? Ineffectiveness(
        IAccessConfigurationSnapshot snapshot,
        IReadOnlyList<AuthorizationAssignment> assignments,
        string key)
    {
        var permission = snapshot.FindPermission(key);

        // A role may still carry a key the catalog has retired. The engine refuses it as unknown;
        // the summary says the same rather than listing it as usable.
        if (permission is null || permission.Status != EntityStatus.Active)
        {
            return DecisionReasonCodes.UnknownPermission;
        }

        if (permission.TargetDimension == ScopeDimension.None)
        {
            return null;
        }

        var carrying = assignments.Where(assignment => assignment.PermissionKeys.Contains(key)).ToArray();

        if (carrying.Any(assignment => ScopeEvaluator.HasApplicableScope(snapshot, assignment, permission.TargetDimension)))
        {
            return null;
        }

        // A brand key whose every reach names a brand the platform has disabled or withdrawn from
        // this product (or the wildcard, with no brand available) is refused per target as
        // unavailable; the summary says the same, so an administrator can tell it from a key that
        // was never given a reach at all.
        return permission.TargetDimension == ScopeDimension.Brand &&
               carrying.Any(assignment => ScopeEvaluator.HasOnlyUnavailableBrandScope(snapshot, assignment))
            ? DecisionReasonCodes.TargetUnavailable
            : DecisionReasonCodes.NoScopeRow;
    }

    private static AssignmentScopeSummary Describe(AuthorizationScopeRow scope)
        => new(scope.Kind.ToString(), ScopeKinds.RequiresValue(scope.Kind) ? scope.Value : null);

    /// <summary>A status that could not be looked up is reported as unknown rather than guessed.</summary>
    private static string Name(EntityStatus? status) => status?.ToString() ?? "Unknown";
}
