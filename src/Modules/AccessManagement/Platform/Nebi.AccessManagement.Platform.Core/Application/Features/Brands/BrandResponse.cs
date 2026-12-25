namespace Nebi.AccessManagement.Platform.Core.Application.Features.Brands;

/// <summary>
/// One brand of an organization, with its availability in each of the organization's products.
/// </summary>
/// <param name="Status">The brand's own, platform-wide status.</param>
/// <param name="Products">
/// One entry per product the brand has an availability row in, whatever the row's status. A
/// product that never received the brand is simply absent.
/// </param>
public sealed record BrandResponse(
    string BrandId,
    string OrganizationId,
    string Name,
    string Status,
    IReadOnlyList<BrandProductResponse> Products);

/// <param name="Available">
/// True only when the brand is active, this row is active, and the organization's subscription
/// to the product is active: exactly when a decision in the product can reach the brand.
/// </param>
public sealed record BrandProductResponse(string ProductId, string Status, bool Available);
