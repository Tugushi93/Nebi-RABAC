using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.PublicContracts;

namespace Nebi.AccessManagement.Core.Application;

/// <summary>
/// The product and organization every product-scoped operation carries, plus who is asking.
/// </summary>
/// <remarks>
/// Nebi has many products and this module serves all of them. What makes that possible without a
/// handler per product is that the context is a parameter: a use case operates inside a resolved
/// product and organization and never names one. Product-specific behaviour, where it genuinely
/// differs, lives in <c>Application/ProductIntegrations</c>.
/// </remarks>
public sealed record AccessContext(string ActorId, string ProductId, string OrganizationId, string? CorrelationId)
{
    public CommitContext ToCommitContext() => new(ActorId, ProductId, OrganizationId, CorrelationId);
}

/// <summary>
/// Resolves and checks the product and organization context, then the actor's administrative
/// right, in that order.
/// </summary>
/// <remarks>
/// The order matters for what a caller learns. An unknown product or organization is reported as
/// such; a real context the actor may not administer is reported as forbidden. Checking the
/// permission first would turn every "not found" into "forbidden" and make the API unusable; the
/// other way round would let an unauthorised caller enumerate which products and organizations
/// exist. The compromise here is deliberate: identifiers are not secret, administrative rights
/// are.
/// </remarks>
internal sealed class AccessContextGuard
{
    private readonly IAccessConfigurationStore _store;
    private readonly IAdministrativeAuthorizer _authorizer;

    public AccessContextGuard(IAccessConfigurationStore store, IAdministrativeAuthorizer authorizer)
    {
        _store = store;
        _authorizer = authorizer;
    }

    /// <summary>Resolves the context and checks one administrative permission.</summary>
    public OperationResult<AccessConfigurationView> Require(AccessContext context, string permissionKey)
    {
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

        if (product.Status != EntityStatus.Active)
        {
            return OperationResult<AccessConfigurationView>.Conflict(
                $"Product '{context.ProductId}' is disabled and its access configuration cannot be changed.");
        }

        var organization = view.FindOrganization(context.OrganizationId);
        if (organization is null)
        {
            return OperationResult<AccessConfigurationView>.NotFound("Organization", context.OrganizationId);
        }

        if (organization.Status != EntityStatus.Active)
        {
            return OperationResult<AccessConfigurationView>.Conflict(
                $"Organization '{context.OrganizationId}' is disabled.");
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
    /// keeps the two apart. This is the guard from section 3.9 of the developer package, in its
    /// narrow form: it covers changes that reach the actor through the group being changed.
    /// </remarks>
    public static OperationResult RefuseSelfGrant(AccessConfigurationView view, string actorId, string groupId)
    {
        var members = view.GetGroupMembers(groupId);

        return members.Any(member => string.Equals(member, actorId, StringComparison.OrdinalIgnoreCase))
            ? OperationResult.Forbidden(
                "An administrator cannot change access of a group they are a member of. " +
                "Ask another administrator to make this change.")
            : OperationResult.Success();
    }
}
