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
        // by who is asking, and who is asking is never something a request may say.
        group.MapGet("/", (HttpContext http, ListOrganizationsHandler handler)
                => EndpointSupport.ToResult(handler.Handle(EndpointSupport.ActorId(http))))
            .WithName("ListOrganizations")
            .WithSummary("Lists the organizations the caller can administer.")
            .WithDescription(
                "Takes no parameters. Filtered to the organizations where the caller holds " +
                "access.directory.read, so an administrator of one organization cannot enumerate the " +
                "others.")
            .Produces<IReadOnlyList<OrganizationResponse>>()
            .Produces(StatusCodes.Status401Unauthorized);
    }
}
