using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.Application.Features.Groups.UpdateGroup;

namespace Nebi.AccessManagement.Core.Application.Features.Groups.GetGroup;

internal sealed class GetGroupHandler
{
    private readonly AccessContextGuard _guard;

    public GetGroupHandler(AccessContextGuard guard) => _guard = guard;

    public OperationResult<GroupResponse> Handle(AccessContext context, string groupId)
    {
        var guard = _guard.Require(context, AdministrativePermissions.DirectoryRead);
        if (!guard.Succeeded)
        {
            return OperationResult<GroupResponse>.From(guard);
        }

        var view = guard.Value!;
        var group = view.FindGroup(groupId);

        // A group of another product or organization is reported as absent rather than as
        // forbidden. Within this context it does not exist.
        if (group is null || !UpdateGroupHandler.GroupBelongsToContext(group, context))
        {
            return OperationResult<GroupResponse>.NotFound("Group", groupId);
        }

        return OperationResult<GroupResponse>.Success(new GroupResponse(
            group.GroupId,
            group.Name,
            group.ProductId,
            group.OrganizationId,
            view.GetGroupMembers(group.GroupId),
            [.. view.GetAssignmentsOfGroup(group.GroupId).Select(assignment => assignment.RoleId)]));
    }
}
