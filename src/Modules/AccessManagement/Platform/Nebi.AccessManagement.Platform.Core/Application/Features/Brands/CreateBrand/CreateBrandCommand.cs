namespace Nebi.AccessManagement.Platform.Core.Application.Features.Brands.CreateBrand;

/// <param name="ProductIds">
/// The organization's products the new brand is available in from the start. Optional: a brand
/// may be created first and given to products later, one by one.
/// </param>
public sealed record CreateBrandCommand(
    string Name,
    string? BrandId = null,
    IReadOnlyList<string>? ProductIds = null);
