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

        group.MapGet("/", (HttpContext http, string organizationId, ListProductsHandler handler)
                => EndpointSupport.ToResult(handler.Handle(EndpointSupport.ActorId(http), organizationId)))
            .WithName("ListProducts")
            .WithSummary("Lists the product catalog.")
            .WithDescription(
                "The platform catalog, with each product's authorization mode and global status. " +
                "Whether **this organization** may use a product is a separate question: see " +
                "`GET /api/platform/organizations/{organizationId}/products`, which reports the " +
                "per-organization status and real availability.")
            .Produces<IReadOnlyList<ProductResponse>>()
            .Produces(StatusCodes.Status403Forbidden);

        group.MapGet("/{productId}", (HttpContext http, string productId, string organizationId, GetProductConfigurationHandler handler)
                => EndpointSupport.ToResult(handler.Handle(EndpointSupport.ActorId(http), organizationId, productId)))
            .WithName("GetProductConfiguration")
            .WithSummary("Gets one product configuration, including its authorization mode.")
            .Produces<ProductResponse>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);
    }
}
