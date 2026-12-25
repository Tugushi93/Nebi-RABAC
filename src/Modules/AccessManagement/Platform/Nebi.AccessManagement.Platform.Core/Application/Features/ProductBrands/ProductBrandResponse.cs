namespace Nebi.AccessManagement.Platform.Core.Application.Features.ProductBrands;

/// <summary>A brand as seen from one product: the per-product availability view.</summary>
/// <param name="BrandStatus">The brand's own, platform-wide status.</param>
/// <param name="Status">The availability row's status in this product, or <c>null</c> when the product was never given the brand here.</param>
/// <param name="Available">
/// True only when the brand is active, the availability row is active, and the organization's
/// subscription to the product is active: exactly when a decision in the product can reach it.
/// </param>
public sealed record ProductBrandResponse(
    string OrganizationId,
    string ProductId,
    string BrandId,
    string Name,
    string BrandStatus,
    string? Status,
    bool Available);
