using Nebi.AccessManagement.Core.Application.Features.Groups.UpdateGroup;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;

namespace Nebi.AccessManagement.Core.Application.Features.Scopes.ConfigureGrantScope;

/// <param name="Scopes">
/// The complete reach of the grant after this call. Sending the whole set rather than appending
/// one row makes the result of the call unambiguous and lets a narrowing change be made in one
/// commit, instead of leaving the grant briefly reaching the union of old and new.
/// </param>
public sealed record ConfigureGrantScopeRequest(IReadOnlyList<ScopeRowRequest> Scopes);

/// <param name="Kind">Person, DirectoryGroup, EveryoneInOrganization, Self, Brand or AllBrandsOfOrganization.</param>
/// <param name="Value">
/// <para>
/// Required for Person, DirectoryGroup and Brand: it names the entity the row reaches, and an
/// empty or whitespace-only string names nothing.
/// </para>
/// <para>
/// Forbidden for Self, EveryoneInOrganization and AllBrandsOfOrganization, which take their
/// meaning from the asker and the grant. Supplying one is refused rather than ignored: a value
/// there describes a reach the kind cannot express, and dropping it would store a broader one
/// than was asked for.
/// </para>
/// </param>
public sealed record ScopeRowRequest(string Kind, string? Value = null);

/// <summary>
/// Replaces the reach of one grant.
/// </summary>
/// <remarks>
/// Scope rows are only meaningful against a grant whose role carries scope-bearing permissions,
/// and only in products that declare ScopedRbac. Both are checked here rather than left to fail
/// quietly at decision time as no_scope_row.
/// </remarks>
internal sealed class ConfigureGrantScopeHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;
    private readonly ProductIntegrations.ProductIntegrationRegistry _integrations;

    public ConfigureGrantScopeHandler(
        AccessContextGuard guard,
        IAccessConfigurationStore store,
        ProductIntegrations.ProductIntegrationRegistry integrations)
    {
        _guard = guard;
        _store = store;
        _integrations = integrations;
    }

    public OperationResult<GrantScopeResponse> Handle(AccessContext context, string grantId, ConfigureGrantScopeRequest request)
    {
        var guard = _guard.Require(context, AdministrativePermissions.ScopeManage);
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

        var product = view.FindProduct(context.ProductId)!;
        if (product.AuthorizationMode != AuthorizationMode.ScopedRbac)
        {
            return OperationResult<GrantScopeResponse>.Invalid(
                $"Product {context.ProductId} declares {product.AuthorizationMode}, which evaluates no scope. " +
                "Configure the product as ScopedRbac first.");
        }

        var selfGrant = AccessContextGuard.RefuseSelfGrant(view, context.ActorId, grant.GroupId);
        if (!selfGrant.Succeeded)
        {
            return OperationResult<GrantScopeResponse>.From(selfGrant);
        }

        // Which scope kinds mean anything here depends on the data the product has. See
        // IProductScopeIntegration.
        var supported = _integrations.SupportedScopeKinds(context.ProductId);
        if (supported.Count == 0)
        {
            return OperationResult<GrantScopeResponse>.Invalid(
                $"Product {context.ProductId} has no scope integration, so no scope kind can be expressed " +
                "for it. Every scope-bearing decision in it would be denied with no_scope_row.");
        }

        // The whole requested set is validated before anything is written. A single bad row
        // rejects the entire call, so a partially valid request can never leave the grant
        // reaching some new rows and none of the old ones.
        var rows = new List<ScopeAssignment>();
        var errors = new List<string>();
        var index = 0;

        foreach (var row in request.Scopes ?? [])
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

                rows.Add(new ScopeAssignment(grantId + "-scope-" + position, grantId, kind, row.Value.Trim()));
                continue;
            }

            // Self, EveryoneInOrganization and AllBrandsOfOrganization take their meaning from
            // the asker and the grant. A supplied value describes a reach the kind cannot
            // express — most often a directory group — and silently dropping it would store a
            // broader reach than the caller asked for. Omitted and null stay acceptable; any
            // other supplied value, including an empty or whitespace-only string, does not.
            if (row.Value is not null)
            {
                errors.Add(
                    $"Row {position}: scope kind {kind} takes no value, but '{row.Value}' was supplied. " +
                    "Omit the value, or use a kind that names an entity.");
                continue;
            }

            rows.Add(new ScopeAssignment(grantId + "-scope-" + position, grantId, kind, null));
        }

        if (errors.Count > 0)
        {
            return OperationResult<GrantScopeResponse>.Invalid(string.Join(" ", errors));
        }

        var commit = _store.Commit(context.ToCommitContext(), draft =>
        {
            var previous = draft.ScopeAssignments.Where(scope => Same(scope.GrantId, grantId)).ToArray();

            draft.ScopeAssignments.RemoveAll(scope => Same(scope.GrantId, grantId));
            draft.ScopeAssignments.AddRange(rows);

            return MutationOutcome.Changed(new AuditEntry(
                "grant.scope.configured",
                nameof(ScopeAssignment),
                grantId,
                Describe(previous),
                Describe(rows)));
        });

        if (!commit.Succeeded)
        {
            return OperationResult<GrantScopeResponse>.From(commit);
        }

        return OperationResult<GrantScopeResponse>.Success(new GrantScopeResponse(
            grantId,
            grant.GroupId,
            grant.RoleId,
            [.. rows.Select(scope => new ScopeRowResponse(scope.ScopeId, scope.Kind.ToString(), scope.Value))]));
    }

    private static string Describe(IReadOnlyList<ScopeAssignment> scopes)
        => scopes.Count == 0
            ? "(none)"
            : string.Join(", ", scopes.Select(scope =>
                ScopeKinds.RequiresValue(scope.Kind) ? scope.Kind + ":" + scope.Value : scope.Kind.ToString()));

    private static bool Same(string? left, string? right)
        => left is not null && right is not null && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
