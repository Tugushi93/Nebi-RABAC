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
    /// <summary>
    /// Resolves the context an administrative operation runs in, and decides whether the actor
    /// may act in it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The order is deliberate. Existence first, so a caller learns "no such product" rather than
    /// "forbidden" for a typo. Then platform authority, which is administrative and unconditional
    /// — a platform administrator must be able to administer a disabled organization or a product
    /// an organization no longer has, because recovering those states is precisely their job.
    /// </para>
    /// <para>
    /// Everyone else then passes three gates: the organization and product must be active, the
    /// <c>access</c> product is platform-managed and refused outright, and the product must be
    /// enabled for this organization. Only then is the ordinary per-organization administrative
    /// permission consulted.
    /// </para>
    /// </remarks>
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

        var organization = view.FindOrganization(context.OrganizationId);
        if (organization is null)
        {
            return OperationResult<AccessConfigurationView>.NotFound("Organization", context.OrganizationId);
        }

        // Platform authority: administrative, and not restricted to one organization. It stops
        // here deliberately — it has granted no product permission to anybody, and the decision
        // engine never reads it.
        if (view.IsPlatformAdministrator(context.ActorId))
        {
            return OperationResult<AccessConfigurationView>.Success(view);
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

        // The access product carries the administrative permissions themselves. Letting an
        // organization administrator configure it would let them appoint further administrators,
        // or assignment themselves whatever they were missing, through ordinary role and group
        // operations. Appointment is a platform operation instead.
        if (IsAccessProduct(context.ProductId))
        {
            return OperationResult<AccessConfigurationView>.Forbidden(
                $"Product '{context.ProductId}' holds the administrative permissions and is managed by the " +
                "Platform Administrator. Organization administrators are assigned through the platform API.");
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

    internal static bool IsAccessProduct(string? productId)
        => string.Equals(productId, AdministrativePermissions.AccessProductId, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Refuses a change that would widen the actor's own access.
    /// </summary>
    /// <remarks>
    /// An administrator who can assignment access can assignment it to themselves, which turns the right to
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
