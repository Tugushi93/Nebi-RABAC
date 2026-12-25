using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Tikito.Core.Application;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Groups;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Groups.GetGroups;

/// <summary>The groups of this organization in Tikito.</summary>
public sealed class GetGroupsHandler
{
    private readonly AccessContextGuard _guard;

    public GetGroupsHandler(AccessContextGuard guard) => _guard = guard;

    public OperationResult<IReadOnlyList<GroupResponse>> Handle(TikitoRequestContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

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
