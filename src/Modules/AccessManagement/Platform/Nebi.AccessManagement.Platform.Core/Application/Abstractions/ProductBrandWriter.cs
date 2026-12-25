using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Platform.Core.Application.Features.Brands;
using Nebi.AccessManagement.Platform.Core.Application.Features.ProductBrands;

namespace Nebi.AccessManagement.Platform.Core.Application.Abstractions;

/// <summary>
/// Gives a brand to one of the organization's products, or takes it away.
/// </summary>
/// <remarks>
/// <para>
/// Availability is per product. A brand enabled for Tikito and never given to another product
/// is reachable in Tikito alone; disabling it for Tikito leaves every other product untouched.
/// </para>
/// <para>
/// Disabling revokes, in the same commit, the explicit Brand scope rows naming the brand on
/// assignments of that product in that organization: the conservative reactivation policy. The
/// availability row itself is kept and switched off, so enabling again is one operation and the
/// history of the link survives; what does not come back by itself is the explicit reach.
/// </para>
/// </remarks>
internal static class ProductBrandWriter
{
    public static OperationResult<ProductBrandResponse> SetStatus(
        PlatformGuard guard,
        IAccessConfigurationStore store,
        string actorId,
        string organizationId,
        string productId,
        string brandId,
        EntityStatus status,
        string? correlationId)
    {
        var authorized = guard.Require(actorId);
        if (!authorized.Succeeded)
        {
            return OperationResult<ProductBrandResponse>.From(authorized);
        }

        var view = authorized.Value!;

        if (view.FindOrganization(organizationId) is null)
        {
            return OperationResult<ProductBrandResponse>.NotFound("Organization", organizationId);
        }

        var product = view.FindProduct(productId);
        if (product is null)
        {
            return OperationResult<ProductBrandResponse>.NotFound("Product", productId);
        }

        var brand = view.FindBrand(brandId);
        if (brand is null || !Identifiers.Same(brand.OrganizationId, organizationId))
        {
            // A brand of another organization is not this organization's to give to anything,
            // and is reported as unknown here rather than as refused.
            return OperationResult<ProductBrandResponse>.NotFound("Brand", brandId);
        }

        // An enabled subscription, not merely a row: a product switched off for the organization is
        // not one a brand can be given to until it is switched back on.
        if (status == EntityStatus.Active && !view.IsProductEnabledForOrganization(organizationId, productId))
        {
            return OperationResult<ProductBrandResponse>.Invalid(
                $"Product '{productId}' is not enabled for organization {organizationId}; enable it before " +
                "giving it a brand.");
        }

        if (status == EntityStatus.Active && product.AuthorizationMode != AuthorizationMode.ScopedRbac)
        {
            return OperationResult<ProductBrandResponse>.Invalid(
                $"Product '{productId}' declares {product.AuthorizationMode} and evaluates no Brand scope; a brand " +
                "cannot be made available in it.");
        }

        var existing = view.FindOrganizationProductBrand(organizationId, productId, brandId);

        // Already in the requested state: nothing to change and nothing to record.
        if (existing is not null && existing.Status == status)
        {
            return OperationResult<ProductBrandResponse>.Success(BrandDescription.DescribeInProduct(view, brand, productId));
        }

        var commit = store.Commit(
            PlatformGuard.Context(actorId, organizationId, productId, correlationId),
            draft =>
            {
                var index = draft.OrganizationProductBrands.FindIndex(link =>
                    Identifiers.Same(link.OrganizationId, organizationId) &&
                    Identifiers.Same(link.ProductId, productId) &&
                    Identifiers.Same(link.BrandId, brandId));

                if (index < 0)
                {
                    if (status == EntityStatus.Disabled)
                    {
                        // Nothing to disable: the product never had the brand. Refusing as not
                        // found keeps a typo from reading as a successful revocation.
                        return MutationOutcome.Rejected(OperationResult.NotFound(
                            $"Availability of brand {brandId} in product {productId}", organizationId));
                    }

                    draft.OrganizationProductBrands.Add(new OrganizationProductBrand(organizationId, productId, brandId, status));
                }
                else
                {
                    draft.OrganizationProductBrands[index] = draft.OrganizationProductBrands[index] with { Status = status };
                }

                var revoked = status == EntityStatus.Active
                    ? []
                    : BrandDescription.RevokeExplicitBrandScopes(draft, organizationId, brandId, productId);

                return MutationOutcome.Changed(new AuditEntry(
                    status == EntityStatus.Active ? "organization.product.brand.enabled" : "organization.product.brand.disabled",
                    nameof(OrganizationProductBrand),
                    organizationId + " -> " + productId + " -> " + brandId,
                    existing?.Status.ToString(),
                    status + (status == EntityStatus.Active ? string.Empty : "; " + BrandDescription.DescribeRevocation(revoked))));
            });

        return commit.Succeeded
            ? OperationResult<ProductBrandResponse>.Success(
                BrandDescription.DescribeInProduct(store.Read(), brand, productId))
            : OperationResult<ProductBrandResponse>.From(commit);
    }
}
