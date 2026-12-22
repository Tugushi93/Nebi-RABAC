using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nebi.AccessManagement.Core.Application.Features.Organizations.ListOrganizations;

namespace Nebi.AccessManagement.Presentation.Endpoints;

internal static class OrganizationEndpoints
{
    public static void MapOrganizationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup(AccessManagementEndpoints.Prefix + "/organizations")
            .WithTags("Access Management / Organizations")
            .RequireAuthorization();

        // The one operation in this API with no input at all: what it returns is decided entirely
        // by who is asking, and who is asking is never something a body may say. It therefore
        // takes no request body rather than an empty one that would imply there is something to
        // fill in.
        group.MapPost("/list", (HttpContext http, ListOrganizationsHandler handler)
                => EndpointSupport.ToResult(handler.Handle(EndpointSupport.ActorId(http))))
            .WithName("ListOrganizations")
            .WithSummary("Lists the organizations the caller can administer.")
            .WithDescription(
                "Takes no request body. Filtered to the organizations where the caller holds " +
                "access.directory.read, so an administrator of one organization cannot enumerate the " +
                "others.")
            .Produces<IReadOnlyList<OrganizationResponse>>()
            .Produces(StatusCodes.Status401Unauthorized);
    }
}
