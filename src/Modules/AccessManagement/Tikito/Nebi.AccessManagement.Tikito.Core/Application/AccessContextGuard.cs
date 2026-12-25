using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;

namespace Nebi.AccessManagement.Tikito.Core.Application;

/// <summary>
/// Resolves the organization a Tikito administrative operation runs in and decides whether the
/// actor may act there.
/// </summary>
/// <remarks>
/// <para>
/// The order is deliberate. Existence first, so a caller learns "no such organization" rather than
/// "forbidden" for a typo. Then platform authority, which is administrative and unconditional: a
/// platform administrator must be able to administer a disabled organization or a product an
/// organization no longer has, because recovering those states is precisely their job.
/// </para>
/// <para>
/// Everyone else then passes three gates: the organization and the product must be active, and
/// the product must be enabled for this organization. Only then is the ordinary per-organization
/// administrative permission consulted, through the engine.
/// </para>
/// <para>
/// Every Tikito use case starts here. The product is not an input: it is Tikito, by
/// construction of the context type, so a request cannot name another.
/// </para>
/// </remarks>
public sealed class AccessContextGuard
{
    private readonly IAccessConfigurationStore _store;
    private readonly IAdministrativeAuthorizer _authorizer;

    public AccessContextGuard(IAccessConfigurationStore store, IAdministrativeAuthorizer authorizer)
    {
        _store = store;
        _authorizer = authorizer;
    }

    public OperationResult<AccessConfigurationView> Require(TikitoRequestContext context, string permissionKey)
    {
        ArgumentNullException.ThrowIfNull(context);

        var view = _store.Read();

        if (string.IsNullOrWhiteSpace(context.ActorId))
        {
            return OperationResult<AccessConfigurationView>.Failure(
                OperationErrorCodes.Unauthenticated,
                "The request carried no authenticated actor.");
        }

        var product = view.FindProduct(context.ProductId);
        if (product is null)
        {
            return OperationResult<AccessConfigurationView>.NotFound("Product", context.ProductId);
        }

        var organization = view.FindOrganization(context.OrganizationId);
        if (organization is null)
        {
            return OperationResult<AccessConfigurationView>.NotFound("Organization", context.OrganizationId);
        }

        // Platform authority: administrative, and not restricted to one organization. It stops
        // here deliberately. It has granted no product permission to anybody, and the decision
        // engine never reads it.
        if (view.IsPlatformAdministrator(context.ActorId))
        {
            return OperationResult<AccessConfigurationView>.Success(view);
        }

        // The session was opened in one organization. Acting in another needs a session opened
        // there: the token says where the identity selected to act, and the configuration says
        // whether that is still true. Both are checked; neither is enough alone.
        if (context.AssertedOrganizationIds is { } asserted &&
            !asserted.Any(id => Identifiers.Same(id, context.OrganizationId)))
        {
            return OperationResult<AccessConfigurationView>.Forbidden(
                $"The session was not opened in organization {context.OrganizationId}. " +
                "Request a token for that organization.");
        }

        if (product.Status != EntityStatus.Active)
        {
            return OperationResult<AccessConfigurationView>.Conflict(
                $"Product '{context.ProductId}' is disabled and its access configuration cannot be changed.");
        }

        if (organization.Status != EntityStatus.Active)
        {
            return OperationResult<AccessConfigurationView>.Conflict(
                $"Organization '{context.OrganizationId}' is disabled.");
        }

        if (!view.IsProductEnabledForOrganization(context.OrganizationId, context.ProductId))
        {
            return OperationResult<AccessConfigurationView>.Conflict(
                $"Product '{context.ProductId}' is not enabled for organization '{context.OrganizationId}'. " +
                "A Platform Administrator must enable it first.");
        }

        var authorized = _authorizer.Authorize(new AdministrativeAction(
            context.ActorId,
            context.OrganizationId,
            context.ProductId,
            permissionKey));

        return authorized.Succeeded
            ? OperationResult<AccessConfigurationView>.Success(view)
            : OperationResult<AccessConfigurationView>.From(authorized);
    }

    /// <summary>
    /// Refuses a change that would widen the actor's own access.
    /// </summary>
    /// <remarks>
    /// An administrator who can grant access can grant it to themselves, which turns the right to
    /// administer into the right to hold everything. Routing such a change through someone else
    /// keeps the two apart. This covers changes that reach the actor through the group being
    /// changed.
    /// </remarks>
    public static OperationResult RefuseSelfGrant(AccessConfigurationView view, string actorId, string groupId)
    {
        ArgumentNullException.ThrowIfNull(view);

        var members = view.GetGroupMembers(groupId);

        return members.Any(member => string.Equals(member, actorId, StringComparison.OrdinalIgnoreCase))
            ? OperationResult.Forbidden(
                "An administrator cannot change access of a group they are a member of. " +
                "Ask another administrator to make this change.")
            : OperationResult.Success();
    }
}
