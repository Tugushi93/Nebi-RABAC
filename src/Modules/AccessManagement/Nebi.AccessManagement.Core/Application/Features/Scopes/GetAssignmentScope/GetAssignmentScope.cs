using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.Application.Features.Groups.UpdateGroup;
using Nebi.AccessManagement.Core.Domain.Entities;

namespace Nebi.AccessManagement.Core.Application.Features.Scopes.GetAssignmentScope;

internal sealed class GetAssignmentScopeHandler
{
    private readonly AccessContextGuard _guard;

    public GetAssignmentScopeHandler(AccessContextGuard guard) => _guard = guard;

    public OperationResult<AssignmentScopeResponse> Handle(AccessContext context, string assignmentId)
    {
        var guard = _guard.Require(context, AdministrativePermissions.DirectoryRead);
        if (!guard.Succeeded)
        {
            return OperationResult<AssignmentScopeResponse>.From(guard);
        }

        var view = guard.Value!;
        var assignment = view.FindAssignment(assignmentId);
        var group = assignment is null ? null : view.FindGroup(assignment.GroupId);

        if (assignment is null || group is null || !UpdateGroupHandler.GroupBelongsToContext(group, context))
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
