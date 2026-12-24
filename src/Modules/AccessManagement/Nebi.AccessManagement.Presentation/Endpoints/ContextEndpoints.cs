using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nebi.AccessManagement.Core.Application.Features.Context;
using Nebi.AccessManagement.Core.Application.Features.Context.GetAccessManagementContext;

namespace Nebi.AccessManagement.Presentation.Endpoints;

/// <summary>
/// The one read an administrative client makes before anything else.
/// </summary>
/// <remarks>
/// Presentation's whole job here is to turn an authenticated request into the use case's input:
/// the actor and the organizations the identity asserts come from claims, the selection comes
/// from the query string, and neither is trusted. Everything that decides anything happens in the
/// use case.
/// </remarks>
internal static class ContextEndpoints
{
    public static void MapContextEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints
            .MapGet(AccessManagementEndpoints.Prefix + "/context",
                (HttpContext http, string? organizationId, GetAccessManagementContextHandler handler)
                    => EndpointSupport.ToResult(handler.Handle(new AccessManagementContextRequest(
                        EndpointSupport.ActorId(http),
                        EndpointSupport.AssertedOrganizationIds(http),
                        organizationId,
                        EndpointSupport.CorrelationId(http)))))
            .RequireAuthorization()
            .WithTags("Access Management / Context")
            .WithName("GetAccessManagementContext")
            .WithSummary("What the authenticated administrator may administer, and where.")
            .WithDescription(
                "**Start here.** One read that lets an administrative client initialise itself: who the " +
                "caller is, which organization they are acting in, which business products of it are " +
                "available, and which administrative actions they may take in each.\n\n" +

                "### Authentication\n" +
                "A bearer token carrying `sub` and, for an organization administrator, one `org` claim " +
                "per active membership. **The product is deliberately not in the token.** Nothing " +
                "product-specific is — no roles, permissions, groups, assignments, scopes or " +
                "capabilities. All of it is resolved from current configuration on every request, so a " +
                "change takes effect immediately and no token is ever reissued to switch product.\n\n" +

                "### Choosing the organization\n" +
                "- One `org` claim and no `organizationId`: the organization is resolved from the " +
                "identity.\n" +
                "- Several `org` claims and no `organizationId`: **400**. The organization is never " +
                "guessed and never defaulted to the first.\n" +
                "- `organizationId` supplied: validated server-side against the claims *and* against " +
                "current membership before anything is read. A client cannot select its way into an " +
                "organization it does not belong to.\n\n" +

                "### Platform Administrator\n" +
                "A Platform Administrator has no organization membership by design. Without " +
                "`organizationId` the response carries `organization: null`, an empty `products` array " +
                "and `platformCapabilities`; the client then uses `GET /api/platform/organizations` to " +
                "offer a selector. With `organizationId` the full context for that organization is " +
                "returned. Platform authority is administrative only and confers no product business " +
                "permission anywhere.\n\n" +

                "### Which products appear\n" +
                "Only business products that are available to administer: the product exists and is " +
                "globally active, the organization exists and is active, and this organization's " +
                "subscription to the product is active. This is not the global catalog. The internal " +
                "`access` product is excluded — it carries the administrative permissions themselves " +
                "and is managed by the platform tier. An organization with no available business " +
                "products returns **200** with an empty array.\n\n" +

                "Products are ordered by `productId` so a client can render them without sorting.\n\n" +

                "### Capabilities\n" +
                "Each flag is one administrative permission the caller actually holds, resolved by the " +
                "authorization engine from the same snapshot as the rest of the response:\n\n" +
                "| Flag | Permission |\n" +
                "|---|---|\n" +
                "| `canViewDirectory` | `access.directory.read` |\n" +
                "| `canManageGroups` | `access.group.manage` |\n" +
                "| `canManageRoles` | `access.role.manage` |\n" +
                "| `canManagePermissions` | `access.permission.manage` |\n" +
                "| `canManageAssignments` | `access.assignment.manage` |\n" +
                "| `canManageScopes` | `access.scope.manage` **and** the product evaluates scope |\n" +
                "| `canViewAudit` | `access.audit.read` |\n\n" +
                "`supportsScopes` and `supportedScopeKinds` come from the product's registered " +
                "integration, so a client branches on capability rather than on `productId`.\n\n" +

                "### This is a description, not a permission\n" +
                "Every management endpoint re-checks the same rules for itself. A stale or tampered " +
                "context changes nothing, because nothing downstream trusts it.\n\n" +

                "### Switching product\n" +
                "A client responsibility. Keep the same token and send a different `productId` to the " +
                "resource endpoints. There is no switch call, no server-side selected product and no " +
                "per-product token, which is what lets two browser tabs administer two products at " +
                "once without interfering.")
            .Produces<AccessManagementContextResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
