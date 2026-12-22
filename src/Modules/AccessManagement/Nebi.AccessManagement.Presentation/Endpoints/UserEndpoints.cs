using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nebi.AccessManagement.Core.Application.Features.Users;
using Nebi.AccessManagement.Core.Application.Features.Users.GetUserAccess;
using Nebi.AccessManagement.Core.Application.Features.Users.ListProductUsers;

namespace Nebi.AccessManagement.Presentation.Endpoints;

internal static class UserEndpoints
{
    public static void MapUserEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup(AccessManagementEndpoints.Prefix + "/users")
            .WithTags("Access Management / Users")
            .RequireAuthorization();

        group.MapPost("/list", (HttpContext http, ListProductUsersBody body, ListProductUsersHandler handler)
                => EndpointSupport.ToResult(handler.Handle(EndpointSupport.Context(http, body.ProductId, body.OrganizationId))))
            .WithName("ListProductUsers")
            .WithSummary("Lists the users who have access to this product in this organization.")
            .WithDescription(
                "Product membership is derived, not stored: a user belongs here exactly when they are in " +
                "at least one group of this product and organization.")
            .Produces<IReadOnlyList<ProductUserResponse>>()
            .Produces(StatusCodes.Status403Forbidden);

        group.MapPost("/get-access", (HttpContext http, GetUserAccessBody body, GetUserAccessHandler handler)
                => EndpointSupport.ToResult(
                    handler.Handle(EndpointSupport.Context(http, body.ProductId, body.OrganizationId), body.UserId)))
            .WithName("GetUserAccess")
            .WithSummary("Shows what one user effectively holds here, and through which grants.")
            .WithDescription(
                "A read for humans. A scope-bearing key listed here means the key is held, not that any " +
                "particular employee or brand is within reach; only a decision answers that, per target.")
            .Produces<UserAccessResponse>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);
    }
}
