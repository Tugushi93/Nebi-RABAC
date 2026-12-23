using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.PublicContracts;

namespace Nebi.AccessManagement.Core.Application.Features.Platform;

/// <summary>
/// Which products an organization may use. Platform authority only.
/// </summary>
/// <remarks>
/// Enabling is idempotent and provisions the product's Default roles in the same commit.
/// Disabling writes one status and deletes nothing: the organization's groups, roles,
/// assignments and scopes all survive, so re-enabling restores the access that was configured
/// rather than an empty product.
/// </remarks>
internal sealed class OrganizationProductHandler
{
    private readonly PlatformGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public OrganizationProductHandler(PlatformGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<IReadOnlyList<OrganizationProductResponse>> List(string actorId, string organizationId)
    {
        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<IReadOnlyList<OrganizationProductResponse>>.From(guard);
        }

        var view = guard.Value!;

        if (view.FindOrganization(organizationId) is null)
        {
            return OperationResult<IReadOnlyList<OrganizationProductResponse>>.NotFound("Organization", organizationId);
        }

        // Every product in the catalog, with this organization's status for it. A product the
        // organization has never been given is reported as NotEnabled rather than omitted, so the
        // list is the whole picture rather than only the good news.
        var products = view.Products
            .OrderBy(product => product.ProductId, StringComparer.Ordinal)
            .Select(product =>
            {
                var link = view.FindOrganizationProduct(organizationId, product.ProductId);

                return new OrganizationProductResponse(
                    organizationId,
                    product.ProductId,
                    product.Name,
                    product.AuthorizationMode.ToString(),
                    product.Status.ToString(),
                    link?.Status.ToString() ?? "NotEnabled",
                    view.IsProductEnabledForOrganization(organizationId, product.ProductId));
            })
            .ToArray();

        return OperationResult<IReadOnlyList<OrganizationProductResponse>>.Success(products);
    }

    public OperationResult<OrganizationProductResponse> Enable(
        string actorId,
        string organizationId,
        string productId,
        string? correlationId)
        => SetStatus(actorId, organizationId, productId, EntityStatus.Active, correlationId);

    public OperationResult<OrganizationProductResponse> Disable(
        string actorId,
        string organizationId,
        string productId,
        string? correlationId)
    {
        // The access product carries the administrative permissions themselves. Disabling it
        // would lock the organization's administrators out of their own organization with no way
        // back except another platform operation, so it is refused outright.
        if (string.Equals(productId, AdministrativePermissions.AccessProductId, StringComparison.OrdinalIgnoreCase))
        {
            return OperationResult<OrganizationProductResponse>.Invalid(
                $"Product '{productId}' carries the administrative permissions and cannot be disabled for an " +
                "organization. Disable the organization instead.");
        }

        return SetStatus(actorId, organizationId, productId, EntityStatus.Disabled, correlationId);
    }

    private OperationResult<OrganizationProductResponse> SetStatus(
        string actorId,
        string organizationId,
        string productId,
        EntityStatus status,
        string? correlationId)
    {
        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<OrganizationProductResponse>.From(guard);
        }

        var view = guard.Value!;

        if (view.FindOrganization(organizationId) is null)
        {
            return OperationResult<OrganizationProductResponse>.NotFound("Organization", organizationId);
        }

        var product = view.FindProduct(productId);
        if (product is null)
        {
            return OperationResult<OrganizationProductResponse>.NotFound("Product", productId);
        }

        if (status == EntityStatus.Active && product.Status != EntityStatus.Active)
        {
            return OperationResult<OrganizationProductResponse>.Invalid(
                $"Product '{productId}' is disabled platform-wide and cannot be enabled for an organization. " +
                "Both the global product and the organization assignment must be active.");
        }

        var existing = view.FindOrganizationProduct(organizationId, productId);
        var provisioned = new List<string>();

        var commit = _store.Commit(
            PlatformGuard.Context(actorId, organizationId, productId, correlationId),
            draft =>
            {
                var index = draft.OrganizationProducts.FindIndex(link =>
                    Same(link.OrganizationId, organizationId) && Same(link.ProductId, productId));

                if (index < 0)
                {
                    draft.OrganizationProducts.Add(new OrganizationProduct(organizationId, productId, status));
                }
                else
                {
                    draft.OrganizationProducts[index] = draft.OrganizationProducts[index] with { Status = status };
                }

                // Provisioning is part of the same commit, so an organization never sees an
                // enabled product without the Default roles that make it usable. It is also
                // idempotent: a second activation, or a re-activation after a disable, finds the
                // existing instances by template and leaves every customisation alone.
                if (status == EntityStatus.Active)
                {
                    provisioned.AddRange(DefaultRoleProvisioning.Provision(draft, organizationId, productId));
                }

                return MutationOutcome.Changed(new AuditEntry(
                    status == EntityStatus.Active ? "organization.product.enabled" : "organization.product.disabled",
                    nameof(OrganizationProduct),
                    organizationId + " -> " + productId,
                    existing?.Status.ToString(),
                    status.ToString()));
            });

        if (!commit.Succeeded)
        {
            return OperationResult<OrganizationProductResponse>.From(commit);
        }

        var updated = _store.Read();

        return OperationResult<OrganizationProductResponse>.Success(new OrganizationProductResponse(
            organizationId,
            productId,
            product.Name,
            product.AuthorizationMode.ToString(),
            product.Status.ToString(),
            status.ToString(),
            updated.IsProductEnabledForOrganization(organizationId, productId)));
    }

    private static bool Same(string? left, string? right)
        => left is not null && right is not null && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
