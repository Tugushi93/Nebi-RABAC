using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.Platform.Core.Application.Features.ProductBrands;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.ProductBrands.GetProductBrands;

/// <summary>
/// Every brand of the organization, seen from one product: which are available there, which are
/// switched off there, and which the product was never given.
/// </summary>
public sealed class GetProductBrandsHandler
{
    private readonly PlatformGuard _guard;

    public GetProductBrandsHandler(PlatformGuard guard) => _guard = guard;

    public OperationResult<IReadOnlyList<ProductBrandResponse>> Handle(string actorId, string organizationId, string productId)
    {
        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<IReadOnlyList<ProductBrandResponse>>.From(guard);
        }

        var view = guard.Value!;

        if (view.FindOrganization(organizationId) is null)
        {
            return OperationResult<IReadOnlyList<ProductBrandResponse>>.NotFound("Organization", organizationId);
        }

        if (view.FindProduct(productId) is null)
        {
            return OperationResult<IReadOnlyList<ProductBrandResponse>>.NotFound("Product", productId);
        }

        return OperationResult<IReadOnlyList<ProductBrandResponse>>.Success(
        [
            .. view.GetBrands(organizationId)
                .OrderBy(brand => brand.BrandId, StringComparer.Ordinal)
                .Select(brand => BrandDescription.DescribeInProduct(view, brand, productId))
        ]);
    }
}
