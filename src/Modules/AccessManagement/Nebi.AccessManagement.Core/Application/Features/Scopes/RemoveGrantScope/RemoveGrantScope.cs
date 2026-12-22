using Nebi.AccessManagement.Core.Application.Features.Groups.UpdateGroup;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;

namespace Nebi.AccessManagement.Core.Application.Features.Scopes.RemoveGrantScope;

/// <summary>
/// Removes all scope rows from a grant.
/// </summary>
/// <remarks>
/// This does not widen access. A scope-bearing permission with no scope row reaches nothing and
/// is denied with no_scope_row, so removing the reach of a grant is a restriction. Non-scoped
/// permissions in the same role keep working, because they never consulted scope.
/// </remarks>
internal sealed class RemoveGrantScopeHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public RemoveGrantScopeHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult Handle(AccessContext context, string grantId)
    {
        var guard = _guard.Require(context, AdministrativePermissions.ScopeManage);
        if (!guard.Succeeded)
        {
            return guard;
        }

        var view = guard.Value!;
        var grant = view.FindGrant(grantId);
        var group = grant is null ? null : view.FindGroup(grant.GroupId);

        if (grant is null || group is null || !UpdateGroupHandler.GroupBelongsToContext(group, context))
        {
            return OperationResult.NotFound("Grant", grantId);
        }

        var existing = view.GetGrantScopes(grantId);
        if (existing.Count == 0)
        {
            return OperationResult.NotFound("Grant scope", grantId);
        }

        return _store.Commit(context.ToCommitContext(), draft =>
        {
            draft.ScopeAssignments.RemoveAll(scope =>
                string.Equals(scope.GrantId, grantId, StringComparison.OrdinalIgnoreCase));

            return MutationOutcome.Changed(new AuditEntry(
                "grant.scope.removed",
                nameof(ScopeAssignment),
                grantId,
                PreviousValue: string.Join(", ", existing.Select(scope => scope.Kind + ":" + scope.Value))));
        });
    }
}
