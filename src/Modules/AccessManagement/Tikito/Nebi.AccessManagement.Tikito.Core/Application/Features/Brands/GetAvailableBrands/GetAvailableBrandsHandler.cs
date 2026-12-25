using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.Tikito.Core.Application;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Brands;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Brands.GetAvailableBrands;

/// <summary>
/// The brands of the organization, with whether Tikito may reach each one here.
/// </summary>
/// <remarks>
/// A read over platform-owned state, offered so an administrator configuring a Tikito reach can
/// see what may be named. Nothing is duplicated: the brands and their availability rows are the
/// platform's, read through the same view every decision reads. Changing them is a platform
/// operation and is not offered here.
/// </remarks>
public sealed class GetAvailableBrandsHandler
{
    private readonly AccessContextGuard _guard;

    public GetAvailableBrandsHandler(AccessContextGuard guard) => _guard = guard;

    public OperationResult<IReadOnlyList<AvailableBrandResponse>> Handle(TikitoRequestContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var guard = _guard.Require(context, AdministrativePermissions.DirectoryRead);
        if (!guard.Succeeded)
        {
            return OperationResult<IReadOnlyList<AvailableBrandResponse>>.From(guard);
        }

        var view = guard.Value!;

        var brands = view.GetBrands(context.OrganizationId)
            .OrderBy(brand => brand.BrandId, StringComparer.Ordinal)
            .Select(brand =>
            {
                var link = view.FindOrganizationProductBrand(context.OrganizationId, context.ProductId, brand.BrandId);

                return new AvailableBrandResponse(
                    brand.BrandId,
                    brand.Name,
                    brand.Status.ToString(),
                    link?.Status.ToString(),
                    view.IsBrandAvailable(context.OrganizationId, context.ProductId, brand.BrandId));
            })
            .ToArray();

        return OperationResult<IReadOnlyList<AvailableBrandResponse>>.Success(brands);
    }
}
