using Nebi.AccessManagement.Core.Domain.Ports;

namespace Nebi.AccessManagement.Core.Application.Features.Products.ListProducts;

/// <summary>
/// The product catalog.
/// </summary>
/// <remarks>
/// Not product-scoped, so it does not use the product context guard. It still requires the actor
/// to hold the directory read permission in the organization they are asking about, which is what
/// keeps the catalog from being an open list for any authenticated caller.
/// </remarks>
internal sealed class ListProductsHandler
{
    private readonly IAccessConfigurationStore _store;
    private readonly IAdministrativeAuthorizer _authorizer;
    private readonly IProxyRoutingInspector _routing;

    public ListProductsHandler(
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
