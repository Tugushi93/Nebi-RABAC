namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Brands;

/// <summary>
/// One brand of the organization as Tikito sees it: whether a Brand scope row may name it.
/// </summary>
/// <param name="BrandStatus">The brand's own, platform-wide status.</param>
/// <param name="ProductStatus">
/// The status of the brand's availability row in Tikito for this organization, or <c>null</c>
/// when Tikito was never given the brand here.
/// </param>
/// <param name="Available">True when both halves are active: the only brands a reach may name.</param>
public sealed record AvailableBrandResponse(
    string BrandId,
    string Name,
    string BrandStatus,
    string? ProductStatus,
    bool Available);
