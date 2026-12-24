using Nebi.AccessManagement.Core.Application.ProductIntegrations;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.PublicContracts;

namespace Nebi.AccessManagement.Core.Application.Features.Context.GetAccessManagementContext;

/// <param name="AssertedOrganizationIds">
/// The organizations the authenticated identity asserts. Presentation reads them from the token;
/// this use case treats them as a claim to be checked, never as authority. Membership and
/// administrative right are verified against the configuration regardless.
/// </param>
/// <param name="RequestedOrganizationId">
/// The organization the client selected, when it selected one. Untrusted input: it is validated
/// against the claims and against current membership before anything is read for it.
/// </param>
public sealed record AccessManagementContextRequest(
    string ActorId,
    IReadOnlyList<string> AssertedOrganizationIds,
    string? RequestedOrganizationId,
    string? CorrelationId);

/// <summary>
/// What the authenticated administrator may administer, and where.
/// </summary>
/// <remarks>
/// <para>
/// One read that lets an administrative client start: who the caller is, which organization they
/// are acting in, which business products of it are available, and which administrative actions
/// they may take in each. A client that has this needs no product in its token and no hardcoded
/// knowledge of which product is the scoped one.
/// </para>
/// <para>
/// <b>Nothing here decides anything.</b> The capabilities are read from the authorization engine
/// through <see cref="IEffectiveAccessReader"/> — the administrative permissions are ordinary
/// permissions of the <c>access</c> product, so "which may this caller use here" is exactly the
/// effective-permissions question, already answered by the engine from one snapshot. There is no
/// second evaluation and no permission check written twice.
/// </para>
/// <para>
/// Administrative rights are organization-scoped in this phase, not product-scoped, so the engine
/// is asked once per organization rather than once per product. The only capability that varies
/// between two products of the same organization is scope management, which additionally requires
/// a product that evaluates scope. That is what keeps this a single evaluation rather than one
/// per product.
/// </para>
/// </remarks>
internal sealed class GetAccessManagementContextHandler
{
    private readonly IAccessConfigurationStore _store;
    private readonly IEffectiveAccessReader _effectiveAccess;
    private readonly ProductIntegrationRegistry _integrations;

    public GetAccessManagementContextHandler(
        IAccessConfigurationStore store,
        IEffectiveAccessReader effectiveAccess,
        ProductIntegrationRegistry integrations)
    {
        _store = store;
        _effectiveAccess = effectiveAccess;
        _integrations = integrations;
    }

    public OperationResult<AccessManagementContextResponse> Handle(AccessManagementContextRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.ActorId))
        {
            return Fail(OperationErrorCodes.Unauthenticated, "The request carried no authenticated actor.");
        }

        // One view for the whole response. Products, statuses and capabilities all describe the
        // same configuration, so a commit landing mid-request cannot produce a context that
        // contradicts itself.
        var view = _store.Read();

        if (view.FindUser(request.ActorId) is not { } user)
        {
            return Forbidden();
        }

        // A disabled account administers nothing, whatever it holds or is appointed to.
        if (user.Status != EntityStatus.Active)
        {
            return Forbidden();
        }

        var isPlatformAdmin = view.IsPlatformAdministrator(request.ActorId);

        var resolved = ResolveOrganization(view, request, isPlatformAdmin);
        if (!resolved.Succeeded)
        {
            return OperationResult<AccessManagementContextResponse>.From(resolved);
        }

        var organization = resolved.Value;

        // A Platform Administrator who selected nothing gets the platform half of the response
        // and an organization selector to fill in the rest.
        if (organization is null)
        {
            return OperationResult<AccessManagementContextResponse>.Success(new AccessManagementContextResponse(
                new ContextUserResponse(user.UserId, user.DisplayName),
                new AdministrationResponse(IsPlatformAdmin: true, IsOrganizationAdmin: false),
                Organization: null,
                Products: [],
                PlatformCapabilities: PlatformCapabilities()));
        }

        var administrative = AdministrativeKeys(request.ActorId, organization.OrganizationId, isPlatformAdmin);

        // Holding none of them is not an administrator. Reported as forbidden rather than as an
        // empty context, so a client is never told it may administer an organization it cannot.
        if (!isPlatformAdmin && !administrative.Contains(AdministrativePermissions.DirectoryRead))
        {
            return Forbidden();
        }

        var products = AvailableProducts(view, organization.OrganizationId, administrative, isPlatformAdmin);

        return OperationResult<AccessManagementContextResponse>.Success(new AccessManagementContextResponse(
            new ContextUserResponse(user.UserId, user.DisplayName),
            new AdministrationResponse(isPlatformAdmin, IsOrganizationAdmin: administrative.Count > 0),
            new ContextOrganizationResponse(
                organization.OrganizationId, organization.Name, organization.Status.ToString()),
            products,
            isPlatformAdmin ? PlatformCapabilities() : null));
    }

    /// <summary>
    /// Which organization this request is about.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Never guessed. A client that selected one must have been entitled to select it; a client
    /// that selected none must be unambiguous. Silently taking the first of several memberships
    /// would make the answer depend on enumeration order and would quietly administer the wrong
    /// organization.
    /// </para>
    /// <para>
    /// A <c>null</c> value with a successful result means "Platform Administrator, no selection",
    /// which is the one case where having no organization is a complete answer.
    /// </para>
    /// </remarks>
    private static OperationResult<Organization?> ResolveOrganization(
        AccessConfigurationView view,
        AccessManagementContextRequest request,
        bool isPlatformAdmin)
    {
        if (!string.IsNullOrWhiteSpace(request.RequestedOrganizationId))
        {
            var requested = view.FindOrganization(request.RequestedOrganizationId);
            if (requested is null)
            {
                // Identifiers are not secret and a typo must not read as a refusal. The same
                // disclosure policy the administrative guard already applies.
                return OperationResult<Organization?>.NotFound("Organization", request.RequestedOrganizationId);
            }

            // Platform authority is not restricted to one organization and needs no membership:
            // administering an organization its administrators cannot reach is the whole point of
            // the tier.
            if (isPlatformAdmin)
            {
                return OperationResult<Organization?>.Success(requested);
            }

            // Two independent checks, and both must hold. The token says where the identity may
            // act; the configuration says whether that is still true.
            var asserted = request.AssertedOrganizationIds.Any(id =>
                string.Equals(id, requested.OrganizationId, StringComparison.OrdinalIgnoreCase));

            if (!asserted || !view.IsActiveMember(request.ActorId, requested.OrganizationId))
            {
                return OperationResult<Organization?>.Forbidden(
                    $"The actor may not administer organization {requested.OrganizationId}.");
            }

            return OperationResult<Organization?>.Success(requested);
        }

        if (isPlatformAdmin)
        {
            return OperationResult<Organization?>.Success(null);
        }

        // What the identity asserts, intersected with what is still true. A membership switched
        // off since the token was issued is not an organization this caller may act in.
        var candidates = request.AssertedOrganizationIds
            .Where(id => view.IsActiveMember(request.ActorId, id))
            .Select(view.FindOrganization)
            .OfType<Organization>()
            .DistinctBy(organization => organization.OrganizationId, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return candidates.Length switch
        {
            1 => OperationResult<Organization?>.Success(candidates[0]),
            0 => OperationResult<Organization?>.Forbidden(
                "The actor has no active organization membership to administer."),
            _ => OperationResult<Organization?>.Invalid(
                "The identity asserts several organizations. Select one with the organizationId " +
                "query parameter.")
        };
    }

    /// <summary>
    /// The administrative permissions the caller currently holds in this organization.
    /// </summary>
    /// <remarks>
    /// Asked of the authorization engine, because that is where the answer lives. The
    /// administrative keys belong to the <c>access</c> product, so this is the ordinary
    /// effective-permissions question and reuses the ordinary answer: one call, one snapshot, the
    /// same context gates and the same reason codes as any other decision.
    /// </remarks>
    private IReadOnlySet<string> AdministrativeKeys(string actorId, string organizationId, bool isPlatformAdmin)
    {
        // Platform authority is administrative and unconditional, exactly as the administrative
        // guard treats it. It is read from the platform administrator table, never inferred from
        // an identifier, and it still confers no product business permission anywhere.
        if (isPlatformAdmin)
        {
            return AdministrativePermissions.All.ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        var access = _effectiveAccess.Read(actorId, organizationId, AdministrativePermissions.AccessProductId);

        return access.EffectivePermissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The business products of this organization that are available to administer.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Both halves of availability are required, which is the rule the engine already applies to
    /// every decision: the product must be globally active, and this organization's subscription
    /// to it must be active. A product that fails either is not in the switcher.
    /// </para>
    /// <para>
    /// The <c>access</c> product is left out. It is the product that carries administrative
    /// permissions, it is managed by the platform tier, and offering it beside HR and CRM would
    /// invite a client to render it as an ordinary business product to be configured.
    /// </para>
    /// </remarks>
    private IReadOnlyList<ContextProductResponse> AvailableProducts(
        AccessConfigurationView view,
        string organizationId,
        IReadOnlySet<string> administrative,
        bool isPlatformAdmin)
        => [.. view.GetOrganizationProducts(organizationId)
            .Where(link => link.Status == EntityStatus.Active)
            .Where(link => !string.Equals(
                link.ProductId, AdministrativePermissions.AccessProductId, StringComparison.OrdinalIgnoreCase))
            .Select(link => view.FindProduct(link.ProductId))
            .OfType<Product>()
            .Where(product => product.Status == EntityStatus.Active)
            .DistinctBy(product => product.ProductId, StringComparer.OrdinalIgnoreCase)
            // Deterministic, so a client renders the same order every time without sorting.
            .OrderBy(product => product.ProductId, StringComparer.Ordinal)
            .Select(product => Describe(product, administrative, isPlatformAdmin))];

    private ContextProductResponse Describe(
        Product product,
        IReadOnlySet<string> administrative,
        bool isPlatformAdmin)
    {
        // What the product's own registered integration accepts, not what the enum can express.
        // A product that evaluates no scope has no integration and therefore no kinds.
        var scopeKinds = _integrations.SupportedScopeKinds(product.ProductId);
        var supportsScopes = product.AuthorizationMode == AuthorizationMode.ScopedRbac && scopeKinds.Count > 0;

        bool Holds(string key) => isPlatformAdmin || administrative.Contains(key);

        return new ContextProductResponse(
            product.ProductId,
            product.Name,
            product.AuthorizationMode.ToString(),
            supportsScopes,
            supportsScopes
                ? [.. scopeKinds.Select(kind => kind.ToString()).OrderBy(kind => kind, StringComparer.Ordinal)]
                : [],
            new ProductCapabilitiesResponse(
                CanViewDirectory: Holds(AdministrativePermissions.DirectoryRead),
                CanManageGroups: Holds(AdministrativePermissions.GroupManage),
                CanManageRoles: Holds(AdministrativePermissions.RoleManage),
                CanManagePermissions: Holds(AdministrativePermissions.PermissionManage),
                CanManageAssignments: Holds(AdministrativePermissions.AssignmentManage),
                // The one capability that is not purely a permission: managing a reach that the
                // product never evaluates is not something to offer.
                CanManageScopes: Holds(AdministrativePermissions.ScopeManage) && supportsScopes,
                CanViewAudit: Holds(AdministrativePermissions.AuditRead)));
    }

    private static PlatformCapabilitiesResponse PlatformCapabilities() => new(
        CanManageOrganizations: true,
        CanManageOrganizationProducts: true,
        CanManageOrganizationAdministrators: true);

    /// <summary>
    /// One refusal for every way of not being an administrator here.
    /// </summary>
    /// <remarks>
    /// A disabled account, a membership that has been switched off, an ordinary user and a
    /// revoked administrator all get the same answer. Which of them applies is exactly the
    /// information a caller who may not look should not be given.
    /// </remarks>
    private static OperationResult<AccessManagementContextResponse> Forbidden()
        => Fail(OperationErrorCodes.Forbidden, "The actor does not hold administrative rights in this context.");

    private static OperationResult<AccessManagementContextResponse> Fail(string code, string message)
        => OperationResult<AccessManagementContextResponse>.Failure(code, message);
}
