using Nebi.AccessManagement.Core.Application.Features.Groups.UpdateGroup;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;

namespace Nebi.AccessManagement.Core.Application.Features.Scopes.RemoveGrantScope;

/// <summary>
/// Removes all scope rows from a grant.
/// </summary>
/// <remarks>
/// <para>
/// This does not widen access. A scope-bearing permission with no scope row reaches nothing and
/// is denied with no_scope_row, so removing the reach of a grant is a restriction. Non-scoped
/// permissions in the same role keep working, because they never consulted scope.
/// </para>
/// <para>
/// It is idempotent. Removing the reach of a grant that already has none answers 204 and writes
/// no audit record: the state the caller asked for is the state they get, and a retry is not a
/// failure. An unknown grant, or one belonging to another organization or product, is still 404.
/// </para>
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
            // Idempotent: the caller asked for a grant that reaches nothing, and it already
            // reaches nothing. Answering 404 would make a retry look like a failure, and
            // committing would write an audit record for a change that did not happen. The
            // grant itself must exist — that check is above — so an unauthorised or unknown
            // grant is still refused rather than reported as a successful removal.
            return OperationResult.Success();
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
