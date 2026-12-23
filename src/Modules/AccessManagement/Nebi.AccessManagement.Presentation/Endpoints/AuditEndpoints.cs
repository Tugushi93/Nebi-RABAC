using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nebi.AccessManagement.Core.Application.Features.Audit.GetAuditHistory;

namespace Nebi.AccessManagement.Presentation.Endpoints;

internal static class AuditEndpoints
{
    public static void MapAuditEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup(AccessManagementEndpoints.Prefix + "/audit")
            .WithTags("Access Management / Audit")
            .RequireAuthorization();

        group.MapGet("/", (HttpContext http, string productId, string organizationId, int? take, GetAuditHistoryHandler handler)
                => EndpointSupport.ToResult(
                    handler.Handle(
                        EndpointSupport.Context(http, productId, organizationId),
                        take ?? AccessManagementEndpoints.DefaultAuditPageSize)))
            .WithName("GetAuditHistory")
            .WithSummary("Reads the administrative change history, newest first.")
            .WithDescription(
                "Administrative change audit, not authorization decision telemetry. Every successful " +
                "configuration change is written here in the same commit as the change itself, so the " +
                "two cannot diverge. Requires access.audit.read.\n\n" +
                "`take` is optional and defaults to 100.")
            .Produces<IReadOnlyList<AuditRecordResponse>>()
            .Produces(StatusCodes.Status403Forbidden);
    }
}
