using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationProducts;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationProducts.GetOrganizationProducts;

/// <summary>Which products one organization may use.</summary>
public sealed class GetOrganizationProductsHandler
{
    private readonly PlatformGuard _guard;

    public GetOrganizationProductsHandler(PlatformGuard guard) => _guard = guard;

    public OperationResult<IReadOnlyList<OrganizationProductResponse>> Handle(string actorId, string organizationId)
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

        // Every product in the catalog, with this organization status for it. A product the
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
}
