using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.Products;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.Products.GetProduct;

/// <summary>One product catalogue entry, and whether the proxy routes it.</summary>
public sealed class GetProductHandler
{
    private readonly IAccessConfigurationStore _store;
    private readonly IAdministrativeAuthorizer _authorizer;
    private readonly IProxyRoutingInspector _routing;

    public GetProductHandler(
        IAccessConfigurationStore store,
        IAdministrativeAuthorizer authorizer,
        IProxyRoutingInspector routing)
    {
        _store = store;
        _authorizer = authorizer;
        _routing = routing;
    }

    public OperationResult<ProductResponse> Handle(string actorId, string organizationId, string productId)
    {
        var authorized = _authorizer.Authorize(new AdministrativeAction(
            actorId,
            organizationId,
            productId,
            AdministrativePermissions.DirectoryRead));

        if (!authorized.Succeeded)
        {
            return OperationResult<ProductResponse>.From(authorized);
        }

        var product = _store.Read().FindProduct(productId);

        return product is null
            ? OperationResult<ProductResponse>.NotFound("Product", productId)
            : OperationResult<ProductResponse>.Success(new ProductResponse(
                product.ProductId,
                product.Name,
                product.AuthorizationMode.ToString(),
                product.Status.ToString(),
                _routing.IsRoutable(product.ProductId)));
    }
}
