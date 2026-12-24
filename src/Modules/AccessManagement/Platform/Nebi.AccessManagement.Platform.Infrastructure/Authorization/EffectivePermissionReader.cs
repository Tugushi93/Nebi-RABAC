using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.Authorization.Features.Decide;

namespace Nebi.AccessManagement.Platform.Infrastructure.Authorization;

/// <summary>
/// Answers the platform's one effective-permission question with the Authorization engine, in process.
/// </summary>
/// <remarks>
/// Holds no rules. It calls the engine once and hands back the effective set. If it ever grows a
/// condition, that condition is in the wrong place. The call is a direct method call rather than
/// a request to the decision endpoint, which is a service-to-service surface for product gateways.
/// </remarks>
internal sealed class EffectivePermissionReader : IEffectivePermissionReader
{
    private readonly IAuthorizationDecisionService _decisions;

    public EffectivePermissionReader(IAuthorizationDecisionService decisions) => _decisions = decisions;

    public IReadOnlyList<string> ReadEffectivePermissionKeys(string userId, string organizationId, string productId)
        => _decisions.GetEffectivePermissions(new EffectivePermissionsInput
        {
            UserId = userId,
            OrganizationId = organizationId,
            ProductId = productId
        }).EffectivePermissions;
}
