using Nebi.AccessManagement.HR.Core.Domain.Services;
using Nebi.AccessManagement.HR.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.HR.Core.Application;
using Nebi.AccessManagement.HR.Core.Application.Features.Scopes;

namespace Nebi.AccessManagement.HR.Core.Application.Features.Scopes.ConfigureAssignmentScope;

/// <summary>
/// Replaces the reach of one HR assignment.
/// </summary>
/// <remarks>
/// Scope rows are only meaningful against an assignment whose role carries scope-bearing
/// permissions, and only in products that declare ScopedRbac. Both are checked here rather than
/// left to fail quietly at decision time as no_scope_row.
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
        HrRequestContext context,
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

        // Which scope kinds mean anything here is HR's own rule. See HrScopePolicy.
        var supported = HrScopePolicy.SupportedScopeKinds;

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

            if (ScopeKinds.RequiresValue(kind))
            {
                // Person, DirectoryGroup and Brand each name one entity. A missing, null, empty
                // or whitespace-only value names nothing, so there is no reach to store.
                if (string.IsNullOrWhiteSpace(row.Value))
                {
                    errors.Add($"Row {position}: scope kind {kind} names a single entity and requires a value.");
                    continue;
                }

                var value = row.Value.Trim();

                // A Brand row must name a brand of this organization that is active and available
                // to HR here. Availability is platform-owned; HR only checks it, so a row can never
                // be stored that grants nothing today and something the day the platform changes.
                if (kind == ScopeKind.Brand)
                {
                    var brand = view.FindBrand(value);

                    if (brand is null || !Identifiers.Same(brand.OrganizationId, context.OrganizationId))
                    {
                        errors.Add($"Row {position}: brand '{value}' does not exist in organization {context.OrganizationId}.");
                        continue;
                    }

                    if (!view.IsBrandAvailable(context.OrganizationId, context.ProductId, value))
                    {
                        errors.Add(
                            $"Row {position}: brand '{value}' is not available to {context.ProductId} in organization " +
                            $"{context.OrganizationId}. A Platform Administrator enables brands per product.");
                        continue;
                    }
                }

                rows.Add(new AssignmentScope(assignmentId + "-scope-" + position, assignmentId, kind, value));
                continue;
            }

            // Self, EveryoneInOrganization and AllBrandsOfOrganization take their meaning from
            // the asker and the assignment. A supplied value describes a reach the kind cannot
            // express, most often a directory group, and silently dropping it would store a
            // broader reach than the caller asked for. Omitted and null stay acceptable; any
            // other supplied value, including an empty or whitespace-only string, does not.
            if (row.Value is not null)
            {
                errors.Add(
                    $"Row {position}: scope kind {kind} takes no value, but '{row.Value}' was supplied. " +
                    "Omit the value, or use a kind that names an entity.");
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
