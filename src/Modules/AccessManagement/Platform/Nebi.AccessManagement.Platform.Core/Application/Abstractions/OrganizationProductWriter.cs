using Nebi.AccessManagement.Core.Application;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.Domain.Services;
using Nebi.AccessManagement.Core.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationProducts;
using Nebi.AccessManagement.Platform.Core.Domain.Services;

namespace Nebi.AccessManagement.Platform.Core.Application.Abstractions;

/// <summary>
/// Sets one organization subscription to one product.
/// </summary>
/// <remarks>
/// Enabling and disabling are the same write with a different status and a different audit
/// action, so they share this. They are separate use cases because what they are allowed to do
/// differs: disabling the access product is refused outright, and only enabling provisions.
/// </remarks>
internal static class OrganizationProductWriter
{
    public static OperationResult<OrganizationProductResponse> SetStatus(
        PlatformGuard guard,
        IAccessConfigurationStore store,
        string actorId,
        string organizationId,
        string productId,
        EntityStatus status,
        string? correlationId)
    {
        var authorized = guard.Require(actorId);
        if (!authorized.Succeeded)
        {
            return OperationResult<OrganizationProductResponse>.From(authorized);
        }

        var view = authorized.Value!;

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

        var commit = store.Commit(
            PlatformGuard.Context(actorId, organizationId, productId, correlationId),
            draft =>
            {
                var index = draft.OrganizationProducts.FindIndex(link =>
                    Identifiers.Same(link.OrganizationId, organizationId) && Identifiers.Same(link.ProductId, productId));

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
                    DefaultRoleProvisioning.Provision(draft, organizationId, productId);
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

        var updated = store.Read();

        return OperationResult<OrganizationProductResponse>.Success(new OrganizationProductResponse(
            organizationId,
            productId,
            product.Name,
            product.AuthorizationMode.ToString(),
            product.Status.ToString(),
            status.ToString(),
            updated.IsProductEnabledForOrganization(organizationId, productId)));
    }
}
