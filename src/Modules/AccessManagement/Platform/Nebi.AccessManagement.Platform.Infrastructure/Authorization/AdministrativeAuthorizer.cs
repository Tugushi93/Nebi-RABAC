using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Microsoft.Extensions.Logging;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.Authorization.Features.Decide;

namespace Nebi.AccessManagement.Platform.Infrastructure.Authorization;

/// <summary>
/// Authorizes administrative operations with the Authorization module, in process.
/// </summary>
/// <remarks>
/// <para>
/// The control plane is protected by the data plane it configures. An administrator is a user
/// holding an access.* permission through an ordinary group, role and assignment in the access
/// product, in the organization the change targets. There is no bypass and no implicit privilege
/// for being authenticated.
/// </para>
/// <para>
/// The call is a direct method call on the Authorization module. It deliberately does not go out
/// through the Authorization Proxy: the proxy is a gateway for product traffic whose own routing
/// and permission configuration is administered here, and routing an internal check back through
/// it would make this module depend on the gateway it configures, with a recursive failure mode
/// the first time either side is misconfigured.
/// </para>
/// <para>
/// <b>Delegation.</b> What is enforced is: the actor holds the permission, in the access product,
/// in the target organization. Per-product delegation, resource ownership beyond the self-assignment
/// guard, and delegated administration boundaries are not implemented; the full model is not
/// agreed. This is a restricted development policy and is listed as such in the README.
/// </para>
/// </remarks>
internal sealed class AdministrativeAuthorizer : IAdministrativeAuthorizer
{
    private readonly IAuthorizationDecisionService _decisions;
    private readonly ILogger<AdministrativeAuthorizer> _logger;

    public AdministrativeAuthorizer(IAuthorizationDecisionService decisions, ILogger<AdministrativeAuthorizer> logger)
    {
        _decisions = decisions;
        _logger = logger;
    }

    public OperationResult Authorize(AdministrativeAction action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (string.IsNullOrWhiteSpace(action.ActorId))
        {
            return OperationResult.Failure(
                OperationErrorCodes.Unauthenticated, "The request carried no authenticated actor.");
        }

        var decision = _decisions.Decide(new AuthorizationDecisionInput
        {
            UserId = action.ActorId,
            OrganizationId = action.OrganizationId,
            ProductId = AdministrativePermissions.AccessProductId,
            PermissionKey = action.PermissionKey
        });

        if (decision.Allowed)
        {
            return OperationResult.Success();
        }

        _logger.LogInformation(
            "Refused administrative action {PermissionKey} on product {TargetProductId} in organization " +
            "{OrganizationId} for actor {ActorId}: {Reason}.",
            action.PermissionKey,
            action.TargetProductId,
            action.OrganizationId,
            action.ActorId,
            decision.Reason);

        // The reason is not returned to the caller. Which administrative permissions exist and
        // which the caller is missing is more than a refused administrator needs to know.
        return OperationResult.Forbidden(
            $"The actor does not hold {action.PermissionKey} in organization {action.OrganizationId}.");
    }
}
