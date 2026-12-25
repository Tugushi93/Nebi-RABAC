using Nebi.AccessManagement.Tikito.Core.Domain.Services;
using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Tikito.Core.Application;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Scopes;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Scopes.ConfigureAssignmentScope;

/// <summary>
/// Replaces the reach of one Tikito assignment with the given set of brand rows.
/// </summary>
/// <remarks>
/// <para>
/// The whole set is validated before anything is written, and the previous rows are replaced in
/// one commit. A row must name a brand of this organization that is active and available to
/// Tikito here, or be the explicit AllBrandsOfOrganization wildcard; nothing else describes a
/// reach Tikito can evaluate.
/// </para>
/// <para>
/// What the row grants stops at the brand's availability. A brand later disabled, platform-wide
/// or for Tikito in this organization, is unreachable at once and its explicit rows are revoked
/// by the platform operation that disabled it; nothing here restores them.
/// </para>
/// </remarks>
public sealed class ConfigureAssignmentScopeHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public ConfigureAssignmentScopeHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<AssignmentScopeResponse> Handle(
        TikitoRequestContext context,
        string assignmentId,
        ConfigureAssignmentScopeCommand command)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(command);

        var guard = _guard.Require(context, AdministrativePermissions.ScopeManage);
        if (!guard.Succeeded)
        {
            return OperationResult<AssignmentScopeResponse>.From(guard);
        }

        var view = guard.Value!;
        var assignment = view.FindAssignment(assignmentId);
        var group = assignment is null ? null : view.FindGroup(assignment.GroupId);

        if (assignment is null || group is null || !GroupOwnership.BelongsTo(group, context))
        {
            return OperationResult<AssignmentScopeResponse>.NotFound("Assignment", assignmentId);
        }

        var product = view.FindProduct(context.ProductId)!;
        if (product.AuthorizationMode != AuthorizationMode.ScopedRbac)
        {
            return OperationResult<AssignmentScopeResponse>.Invalid(
                $"Product {context.ProductId} declares {product.AuthorizationMode}, which evaluates no scope. " +
                "Configure the product as ScopedRbac first.");
        }

        var selfGrant = AccessContextGuard.RefuseSelfGrant(view, context.ActorId, assignment.GroupId);
        if (!selfGrant.Succeeded)
        {
            return OperationResult<AssignmentScopeResponse>.From(selfGrant);
        }

        // Which scope kinds mean anything here is Tikito's own rule. See TikitoScopePolicy.
        var supported = TikitoScopePolicy.SupportedScopeKinds;

        // The whole requested set is validated before anything is written. A single bad row
        // rejects the entire call, so a partially valid request can never leave the assignment
        // reaching some new rows and none of the old ones.
        var rows = new List<AssignmentScope>();
        var errors = new List<string>();
        var index = 0;

        foreach (var row in command.Scopes ?? [])
        {
            var position = index++;

            if (!Enum.TryParse<ScopeKind>(row.Kind, ignoreCase: true, out var kind) || !Enum.IsDefined(kind))
            {
                errors.Add(
                    $"Row {position}: scope kind '{row.Kind}' is not supported. Supported kinds: " +
                    string.Join(", ", Enum.GetNames<ScopeKind>()) + ".");
                continue;
            }

            if (!supported.Contains(kind))
            {
                errors.Add(
                    $"Row {position}: product {context.ProductId} does not support scope kind {kind}. " +
                    "Supported here: " + string.Join(", ", supported.Select(value => value.ToString())) + ".");
                continue;
            }

            if (kind == ScopeKind.Brand)
            {
                if (string.IsNullOrWhiteSpace(row.Value))
                {
                    errors.Add($"Row {position}: scope kind {kind} names a single brand and requires a value.");
                    continue;
                }

                var brandId = row.Value.Trim();
                var brand = view.FindBrand(brandId);

                // A brand of another organization, a disabled brand, or one Tikito was never
                // given here is not a reach: configuring it would store a row that grants nothing
                // today and might grant something the day the platform changes its mind.
                if (brand is null || !Identifiers.Same(brand.OrganizationId, context.OrganizationId))
                {
                    errors.Add($"Row {position}: brand '{brandId}' does not exist in organization {context.OrganizationId}.");
                    continue;
                }

                if (!view.IsBrandAvailable(context.OrganizationId, context.ProductId, brandId))
                {
                    errors.Add(
                        $"Row {position}: brand '{brandId}' is not available to {context.ProductId} in organization " +
                        $"{context.OrganizationId}. A Platform Administrator enables brands per product.");
                    continue;
                }

                rows.Add(new AssignmentScope(assignmentId + "-scope-" + position, assignmentId, kind, brandId));
                continue;
            }

            // AllBrandsOfOrganization takes its meaning from the assignment. A supplied value
            // describes a reach the kind cannot express, and silently dropping it would store a
            // broader reach than the caller asked for.
            if (row.Value is not null)
            {
                errors.Add(
                    $"Row {position}: scope kind {kind} takes no value, but '{row.Value}' was supplied. " +
                    "Omit the value, or use Brand to name one brand.");
                continue;
            }

            rows.Add(new AssignmentScope(assignmentId + "-scope-" + position, assignmentId, kind, null));
        }

        if (errors.Count > 0)
        {
            return OperationResult<AssignmentScopeResponse>.Invalid(string.Join(" ", errors));
        }

        var commit = _store.Commit(context.ToCommitContext(), draft =>
        {
            var previous = draft.AssignmentScopes
                .Where(scope => Identifiers.Same(scope.AssignmentId, assignmentId))
                .ToArray();

            draft.AssignmentScopes.RemoveAll(scope => Identifiers.Same(scope.AssignmentId, assignmentId));
            draft.AssignmentScopes.AddRange(rows);

            return MutationOutcome.Changed(new AuditEntry(
                "assignment.scope.configured",
                nameof(AssignmentScope),
                assignmentId,
                Describe(previous),
                Describe(rows)));
        });

        if (!commit.Succeeded)
        {
            return OperationResult<AssignmentScopeResponse>.From(commit);
        }

        return OperationResult<AssignmentScopeResponse>.Success(new AssignmentScopeResponse(
            assignmentId,
            assignment.GroupId,
            assignment.RoleId,
            [.. rows.Select(scope => new AssignmentScopeRowResponse(scope.AssignmentScopeId, scope.Kind.ToString(), scope.Value))]));
    }

    private static string Describe(IReadOnlyList<AssignmentScope> scopes)
        => scopes.Count == 0
            ? "(none)"
            : string.Join(", ", scopes.Select(scope =>
                ScopeKinds.RequiresValue(scope.Kind) ? scope.Kind + ":" + scope.Value : scope.Kind.ToString()));
}
