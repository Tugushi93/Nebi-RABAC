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

/// <param name="Kind">Person, DirectoryGroup, EveryoneInOrganization, Self, HolderGroup, Brand or AllBrandsOfOrganization.</param>
/// <param name="Value">
/// Required for Person, DirectoryGroup, Brand and HolderGroup. Must be omitted for the others.
/// For HolderGroup it is the relation selector, currently only <c>my_units</c>.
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

        var rows = new List<ScopeAssignment>();
        var index = 0;

        foreach (var row in request.Scopes ?? [])
        {
            if (!Enum.TryParse<ScopeKind>(row.Kind, ignoreCase: true, out var kind) || !Enum.IsDefined(kind))
            {
                return OperationResult<GrantScopeResponse>.Invalid(
                    $"Scope kind {row.Kind} is not supported. Supported kinds: " +
                    string.Join(", ", Enum.GetNames<ScopeKind>()) + ".");
            }

            if (!supported.Contains(kind))
            {
                return OperationResult<GrantScopeResponse>.Invalid(
                    $"Product {context.ProductId} does not support scope kind {kind}. Supported here: " +
                    string.Join(", ", supported.Select(value => value.ToString())) + ".");
            }

            rows.Add(new ScopeAssignment(
                grantId + "-scope-" + index++,
                grantId,
                kind,
                ScopeKinds.RequiresValue(kind) ? row.Value?.Trim() : null));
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
