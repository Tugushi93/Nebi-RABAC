using Nebi.AccessManagement.Core.Domain.Ports;

namespace Nebi.AccessManagement.Core.Application.Features.Products.GetProductConfiguration;

internal sealed class GetProductConfigurationHandler
{
    private readonly IAccessConfigurationStore _store;
    private readonly IAdministrativeAuthorizer _authorizer;
    private readonly IProxyRoutingInspector _routing;

    public GetProductConfigurationHandler(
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
