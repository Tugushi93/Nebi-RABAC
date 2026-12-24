using Nebi.AccessManagement.Core.Application.Features.Groups.UpdateGroup;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;

namespace Nebi.AccessManagement.Core.Application.Features.Scopes.RemoveAssignmentScope;

/// <summary>
/// Removes all scope rows from a assignment.
/// </summary>
/// <remarks>
/// <para>
/// This does not widen access. A scope-bearing permission with no scope row reaches nothing and
/// is denied with no_scope_row, so removing the reach of a assignment is a restriction. Non-scoped
/// permissions in the same role keep working, because they never consulted scope.
/// </para>
/// <para>
/// It is idempotent. Removing the reach of a assignment that already has none answers 204 and writes
/// no audit record: the state the caller asked for is the state they get, and a retry is not a
/// failure. An unknown assignment, or one belonging to another organization or product, is still 404.
/// </para>
/// </remarks>
internal sealed class RemoveAssignmentScopeHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public RemoveAssignmentScopeHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult Handle(AccessContext context, string assignmentId)
    {
        var guard = _guard.Require(context, AdministrativePermissions.ScopeManage);
        if (!guard.Succeeded)
        {
            return guard;
        }

        var view = guard.Value!;
        var assignment = view.FindAssignment(assignmentId);
        var group = assignment is null ? null : view.FindGroup(assignment.GroupId);

        if (assignment is null || group is null || !UpdateGroupHandler.GroupBelongsToContext(group, context))
        {
            return OperationResult.NotFound("Assignment", assignmentId);
        }

        var existing = view.GetAssignmentScopes(assignmentId);
        if (existing.Count == 0)
        {
            // Idempotent: the caller asked for a assignment that reaches nothing, and it already
            // reaches nothing. Answering 404 would make a retry look like a failure, and
            // committing would write an audit record for a change that did not happen. The
            // assignment itself must exist — that check is above — so an unauthorised or unknown
            // assignment is still refused rather than reported as a successful removal.
            return OperationResult.Success();
        }

        return _store.Commit(context.ToCommitContext(), draft =>
        {
            draft.AssignmentScopes.RemoveAll(scope =>
                string.Equals(scope.AssignmentId, assignmentId, StringComparison.OrdinalIgnoreCase));

            return MutationOutcome.Changed(new AuditEntry(
                "assignment.scope.removed",
                nameof(AssignmentScope),
                assignmentId,
                PreviousValue: string.Join(", ", existing.Select(scope => scope.Kind + ":" + scope.Value))));
        });
    }
}
