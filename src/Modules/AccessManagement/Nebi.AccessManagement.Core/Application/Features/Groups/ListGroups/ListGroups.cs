using Nebi.AccessManagement.Core.Domain.Ports;
namespace Nebi.AccessManagement.Core.Application.Features.Groups.ListGroups;

internal sealed class ListGroupsHandler
{
    private readonly AccessContextGuard _guard;

    public ListGroupsHandler(AccessContextGuard guard) => _guard = guard;

    public OperationResult<IReadOnlyList<GroupResponse>> Handle(AccessContext context)
    {
        var guard = _guard.Require(context, AdministrativePermissions.DirectoryRead);
        if (!guard.Succeeded)
        {
            return OperationResult<IReadOnlyList<GroupResponse>>.From(guard);
        }

        var view = guard.Value!;

        var groups = view
            .GetGroups(context.ProductId, context.OrganizationId)
            .OrderBy(group => group.GroupId, StringComparer.Ordinal)
            .Select(group => new GroupResponse(
                group.GroupId,
                group.Name,
                group.ProductId,
                group.OrganizationId,
                view.GetGroupMembers(group.GroupId),
                [.. view.GetAssignmentsOfGroup(group.GroupId).Select(assignment => assignment.RoleId)]))
            .ToArray();

        return OperationResult<IReadOnlyList<GroupResponse>>.Success(groups);
    }
}
