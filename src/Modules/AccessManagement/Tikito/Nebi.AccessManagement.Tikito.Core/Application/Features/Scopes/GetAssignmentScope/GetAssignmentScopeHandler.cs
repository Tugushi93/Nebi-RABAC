using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.Tikito.Core.Application;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Scopes;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Scopes.GetAssignmentScope;

/// <summary>The reach currently configured on one Tikito assignment.</summary>
public sealed class GetAssignmentScopeHandler
{
    private readonly AccessContextGuard _guard;

    public GetAssignmentScopeHandler(AccessContextGuard guard) => _guard = guard;

    public OperationResult<AssignmentScopeResponse> Handle(TikitoRequestContext context, string assignmentId)
    {
        ArgumentNullException.ThrowIfNull(context);

        var guard = _guard.Require(context, AdministrativePermissions.DirectoryRead);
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

        var scopes = view.GetAssignmentScopes(assignmentId)
            .Select(scope => new AssignmentScopeRowResponse(scope.AssignmentScopeId, scope.Kind.ToString(), scope.Value))
            .OrderBy(scope => scope.AssignmentScopeId, StringComparer.Ordinal)
            .ToArray();

        return OperationResult<AssignmentScopeResponse>.Success(
            new AssignmentScopeResponse(assignment.AssignmentId, assignment.GroupId, assignment.RoleId, scopes));
    }
}
