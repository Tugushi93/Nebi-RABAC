using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.Products;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.Products.GetProducts;

/// <summary>
/// The product catalogue.
/// </summary>
/// <remarks>
/// Cross-product, so it is not behind a product context guard. It still requires the actor to
/// hold the directory read permission in the organization they are asking about, which is what
/// keeps the catalogue from being an open list for any authenticated caller.
/// </remarks>
public sealed class GetProductsHandler
{
    private readonly IAccessConfigurationStore _store;
    private readonly IAdministrativeAuthorizer _authorizer;
    private readonly IProxyRoutingInspector _routing;

    public GetProductsHandler(
        IAccessConfigurationStore store,
        IAdministrativeAuthorizer authorizer,
        IProxyRoutingInspector routing)
    {
        _store = store;
        _authorizer = authorizer;
        _routing = routing;
    }

    public OperationResult<IReadOnlyList<ProductResponse>> Handle(string actorId, string organizationId)
    {
        var authorized = _authorizer.Authorize(new AdministrativeAction(
            actorId,
            organizationId,
            AdministrativePermissions.AccessProductId,
            AdministrativePermissions.DirectoryRead));

        if (!authorized.Succeeded)
        {
            return OperationResult<IReadOnlyList<ProductResponse>>.From(authorized);
        }

        var products = _store.Read().Products
            .OrderBy(product => product.ProductId, StringComparer.Ordinal)
            .Select(product => new ProductResponse(
                product.ProductId,
                product.Name,
                product.AuthorizationMode.ToString(),
                product.Status.ToString(),
                _routing.IsRoutable(product.ProductId)))
            .ToArray();

        return OperationResult<IReadOnlyList<ProductResponse>>.Success(products);
    }
}
