using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Users;
using Nebi.Authorization.Features.Decide;

namespace Nebi.AccessManagement.Tikito.Infrastructure.Authorization;

/// <summary>
/// Answers the configured-and-effective question with the Authorization module, in process.
/// </summary>
/// <remarks>
/// <para>
/// The same inversion as <see cref="AdministrativeAuthorizer"/>, for the same reason: the policy
/// belongs to the engine, Tikito.Core does not reference the engine, so the dependency is turned
/// round through a port Tikito owns and lands here, in the one Tikito layer that knows both sides.
/// </para>
/// <para>
/// This class holds no rules. It calls the engine once and renames the result into the shape the
/// API publishes. If it ever grows a condition, that condition is in the wrong place.
/// </para>
/// <para>
/// The call is a direct method call. It deliberately does not go out through the decision
/// endpoint: that is a service-to-service surface for product gateways, and asking it the same
/// question once per permission key would turn one administrative read into an N+1 of HTTP
/// requests answering questions the engine can answer in a single pass over one snapshot.
/// </para>
/// </remarks>
internal sealed class EffectiveAccessReader : IEffectiveAccessReader
{
    private readonly IAuthorizationDecisionService _decisions;

    public EffectiveAccessReader(IAuthorizationDecisionService decisions)
    {
        _decisions = decisions;
    }

    public UserAccessResponse Read(string userId, string organizationId, string productId)
    {
        var result = _decisions.GetEffectivePermissions(new EffectivePermissionsInput
        {
            UserId = userId,
            OrganizationId = organizationId,
            ProductId = productId
        });

        return new UserAccessResponse(
            userId,
            productId,
            organizationId,
            result.Context.UserStatus,
            result.Context.MembershipStatus,
            result.Context.OrganizationStatus,
            result.Context.ProductStatus,
            result.Context.IsProductEnabled,
            result.Reason,
            result.ConfiguredPermissions,
            result.EffectivePermissions,
            [.. result.IneffectivePermissions.Select(
                permission => new IneffectivePermissionResponse(permission.PermissionKey, permission.Reason))],
            [.. result.Assignments.Select(Map)]);
    }

    private static UserAssignmentResponse Map(EffectiveAssignmentSummary assignment) => new(
        assignment.AssignmentId,
        assignment.GroupId,
        assignment.GroupName,
        assignment.RoleId,
        assignment.RoleName,
        assignment.PermissionKeys,
        [.. assignment.Scopes.Select(scope => new UserAssignmentScopeResponse(scope.Kind, scope.Value))]);
}
