using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nebi.AccessManagement.Core.Application.Features.Products;
using Nebi.AccessManagement.Core.Application.Features.Products.GetProductConfiguration;
using Nebi.AccessManagement.Core.Application.Features.Products.ListProducts;

namespace Nebi.AccessManagement.Presentation.Endpoints;

internal static class ProductEndpoints
{
    public static void MapProductEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup(AccessManagementEndpoints.Prefix + "/products")
            .WithTags("Access Management / Products")
            .RequireAuthorization();

        group.MapPost("/list", (HttpContext http, ListProductsBody body, ListProductsHandler handler)
                => EndpointSupport.ToResult(handler.Handle(EndpointSupport.ActorId(http), body.OrganizationId)))
            .WithName("ListProducts")
            .WithSummary("Lists the product catalog.")
            .WithDescription(
                "Each product reports whether the proxy actually routes it. Registering a product here " +
                "does not make it reachable: trusted route metadata and a permission manifest are " +
                "deployment configuration applied to the proxy separately.")
            .Produces<IReadOnlyList<ProductResponse>>()
            .Produces(StatusCodes.Status403Forbidden);

        group.MapPost("/get", (HttpContext http, GetProductBody body, GetProductConfigurationHandler handler)
                => EndpointSupport.ToResult(
                    handler.Handle(EndpointSupport.ActorId(http), body.OrganizationId, body.ProductId)))
            .WithName("GetProductConfiguration")
            .WithSummary("Gets one product configuration, including its authorization mode.")
            .Produces<ProductResponse>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);
    }
}
