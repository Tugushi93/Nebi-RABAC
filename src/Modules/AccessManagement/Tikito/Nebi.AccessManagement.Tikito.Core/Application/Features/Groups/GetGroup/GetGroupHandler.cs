using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Tikito.Core.Application;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Groups;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Groups.GetGroup;

/// <summary>One Tikito group with its members and the roles assigned to it.</summary>
public sealed class GetGroupHandler
{
    private readonly AccessContextGuard _guard;

    public GetGroupHandler(AccessContextGuard guard) => _guard = guard;

    public OperationResult<GroupResponse> Handle(TikitoRequestContext context, string groupId)
    {
        ArgumentNullException.ThrowIfNull(context);

        var guard = _guard.Require(context, AdministrativePermissions.DirectoryRead);
        if (!guard.Succeeded)
        {
            return OperationResult<GroupResponse>.From(guard);
        }

        var view = guard.Value!;
        var group = view.FindGroup(groupId);

        // A group of another product or organization is reported as absent rather than as
        // forbidden. Within this context it does not exist.
        if (group is null || !GroupOwnership.BelongsTo(group, context))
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
