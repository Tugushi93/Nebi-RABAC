using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Tikito.Core.Application;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Users;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Users.GetUsers;

/// <summary>
/// The users who have access to Tikito in this organization.
/// </summary>
/// <remarks>
/// Product membership is derived rather than stored: a user belongs to Tikito here exactly when they
/// are in at least one Tikito group in this organization. There is no separate membership row to
/// keep in step with the groups, and no way for the two to disagree.
/// </remarks>
public sealed class GetUsersHandler
{
    private readonly AccessContextGuard _guard;

    public GetUsersHandler(AccessContextGuard guard) => _guard = guard;

    public OperationResult<IReadOnlyList<ProductUserResponse>> Handle(TikitoRequestContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var guard = _guard.Require(context, AdministrativePermissions.DirectoryRead);
        if (!guard.Succeeded)
        {
            return OperationResult<IReadOnlyList<ProductUserResponse>>.From(guard);
        }

        var view = guard.Value!;
        var groupsByUser = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var group in view.GetGroups(context.ProductId, context.OrganizationId))
        {
            foreach (var userId in view.GetGroupMembers(group.GroupId))
            {
                if (!groupsByUser.TryGetValue(userId, out var groups))
                {
                    groups = [];
                    groupsByUser[userId] = groups;
                }

                groups.Add(group.GroupId);
            }
        }

        var users = groupsByUser
            .Select(entry => new
            {
                User = view.FindUser(entry.Key),
                Groups = entry.Value
            })
            .Where(entry => entry.User is not null)
            .Select(entry => new ProductUserResponse(
                entry.User!.UserId,
                entry.User.DisplayName,
                entry.User.Status.ToString(),
                [.. entry.Groups.OrderBy(groupId => groupId, StringComparer.Ordinal)]))
            .OrderBy(user => user.UserId, StringComparer.Ordinal)
            .ToArray();

        return OperationResult<IReadOnlyList<ProductUserResponse>>.Success(users);
    }
}
