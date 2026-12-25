using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.Platform.Core.Application.Features.Brands;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.Brands.GetBrands;

/// <summary>The brands of one organization, with their availability in each of its products.</summary>
public sealed class GetBrandsHandler
{
    private readonly PlatformGuard _guard;

    public GetBrandsHandler(PlatformGuard guard) => _guard = guard;

    public OperationResult<IReadOnlyList<BrandResponse>> Handle(string actorId, string organizationId)
    {
        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<IReadOnlyList<BrandResponse>>.From(guard);
        }

        var view = guard.Value!;

        if (view.FindOrganization(organizationId) is null)
        {
            return OperationResult<IReadOnlyList<BrandResponse>>.NotFound("Organization", organizationId);
        }

        return OperationResult<IReadOnlyList<BrandResponse>>.Success(
        [
            .. view.GetBrands(organizationId)
                .OrderBy(brand => brand.BrandId, StringComparer.Ordinal)
                .Select(brand => BrandDescription.Describe(view, brand))
        ]);
    }
}
