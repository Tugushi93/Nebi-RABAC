using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nebi.AccessManagement.Core.Application.Features.Audit.GetAuditHistory;
using Nebi.AccessManagement.Core.Application.Features.Platform;

namespace Nebi.AccessManagement.Presentation.Endpoints;

/// <summary>
/// The platform administrative surface: the one authority above the organization.
/// </summary>
/// <remarks>
/// <para>
/// Every route here requires an active <c>PlatformAdministrator</c> row and refuses an
/// organization administrator with 403, however complete their <c>access.*</c> assignments are.
/// </para>
/// <para>
/// <b>These routes are REST-shaped</b> — GET to read, POST to create, PUT for updates and
/// idempotent relationship configuration, DELETE to remove — while the existing
/// <c>/api/access-management</c> surface stays use-case-shaped (POST with one body, including
/// reads). The split is deliberate: the existing contracts are preserved untouched, and the new
/// surface follows the HTTP semantics asked for. No GET here takes a body.
/// </para>
/// </remarks>
internal static class PlatformEndpoints
{
    public const string Prefix = "/api/platform";

    public static IEndpointRouteBuilder MapPlatformEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var organizations = endpoints
            .MapGroup(Prefix + "/organizations")
            .WithTags("Platform / Organizations")
            .RequireAuthorization();

        organizations.MapGet("/", (HttpContext http, OrganizationAdministrationHandler handler)
                => EndpointSupport.ToResult(handler.List(EndpointSupport.ActorId(http), EndpointSupport.CorrelationId(http))))
            .WithName("PlatformListOrganizations")
            .WithSummary("Lists every organization, with its enabled products and administrators.")
            .WithDescription(
                "Unfiltered, unlike the organization-scoped `/api/access-management/organizations/list`: " +
                "the platform tier is not restricted to one organization.")
            .Produces<IReadOnlyList<PlatformOrganizationResponse>>()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        organizations.MapGet("/{organizationId}", (HttpContext http, string organizationId, OrganizationAdministrationHandler handler)
                => EndpointSupport.ToResult(handler.Get(EndpointSupport.ActorId(http), organizationId)))
            .WithName("PlatformGetOrganization")
            .WithSummary("Gets one organization.")
            .Produces<PlatformOrganizationResponse>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        organizations.MapPost("/", (HttpContext http, CreateOrganizationRequest body, OrganizationAdministrationHandler handler)
                => EndpointSupport.ToCreated(
                    handler.Create(EndpointSupport.ActorId(http), body, EndpointSupport.CorrelationId(http)),
                    Prefix + "/organizations"))
            .WithName("PlatformCreateOrganization")
            .WithSummary("Registers an organization and makes it administrable.")
            .WithDescription(
                "Enables the `access` product for it and provisions its Organization Administrator and " +
                "Access Auditor Default roles, in the same commit. Without that the organization would " +
                "exist with no way to appoint its first administrator.")
            .Produces<PlatformOrganizationResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status409Conflict);

        organizations.MapPut("/{organizationId}", (HttpContext http, string organizationId, RenameOrganizationRequest body, OrganizationAdministrationHandler handler)
                => EndpointSupport.ToResult(
                    handler.Rename(EndpointSupport.ActorId(http), organizationId, body, EndpointSupport.CorrelationId(http))))
            .WithName("PlatformRenameOrganization")
            .WithSummary("Renames an organization.")
            .Produces<PlatformOrganizationResponse>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        organizations.MapPut("/{organizationId}/status", (HttpContext http, string organizationId, SetOrganizationStatusRequest body, OrganizationAdministrationHandler handler)
                => EndpointSupport.ToResult(
                    handler.SetStatus(EndpointSupport.ActorId(http), organizationId, body, EndpointSupport.CorrelationId(http))))
            .WithName("PlatformSetOrganizationStatus")
            .WithSummary("Enables or disables an organization.")
            .WithDescription(
                "Disabling denies every decision in the organization immediately and deletes nothing, so " +
                "enabling it again restores exactly the access that was configured.")
            .Produces<PlatformOrganizationResponse>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        // ---- products of an organization --------------------------------------------------------

        organizations.MapGet("/{organizationId}/products", (HttpContext http, string organizationId, OrganizationProductHandler handler)
                => EndpointSupport.ToResult(handler.List(EndpointSupport.ActorId(http), organizationId)))
            .WithName("PlatformListOrganizationProducts")
            .WithSummary("Lists every product with this organization's status for it.")
            .WithDescription(
                "`available` is the authorization answer: it is true only when the product is globally " +
                "active **and** enabled for this organization. A product never given to the organization " +
                "is reported as `NotEnabled` rather than omitted.")
            .Produces<IReadOnlyList<OrganizationProductResponse>>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        organizations.MapPut("/{organizationId}/products/{productId}", (HttpContext http, string organizationId, string productId, OrganizationProductHandler handler)
                => EndpointSupport.ToResult(
                    handler.Enable(EndpointSupport.ActorId(http), organizationId, productId, EndpointSupport.CorrelationId(http))))
            .WithName("PlatformEnableOrganizationProduct")
            .WithSummary("Enables a product for an organization.")
            .WithDescription(
                "Idempotent, and provisions the product's Default Roles for this organization in the same " +
                "commit. Re-enabling a product the organization had before restores its existing roles " +
                "untouched: a customised Default Role is never reset.")
            .Produces<OrganizationProductResponse>()
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        organizations.MapDelete("/{organizationId}/products/{productId}", (HttpContext http, string organizationId, string productId, OrganizationProductHandler handler)
                => EndpointSupport.ToResult(
                    handler.Disable(EndpointSupport.ActorId(http), organizationId, productId, EndpointSupport.CorrelationId(http))))
            .WithName("PlatformDisableOrganizationProduct")
            .WithSummary("Disables a product for an organization.")
            .WithDescription(
                "Authorization denies immediately with `product_not_enabled_for_organization`. Nothing is " +
                "deleted: groups, roles, assignments and scopes all survive for re-enabling.")
            .Produces<OrganizationProductResponse>()
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        // ---- administrators of an organization --------------------------------------------------

        organizations.MapGet("/{organizationId}/administrators", (HttpContext http, string organizationId, OrganizationAdministratorHandler handler)
                => EndpointSupport.ToResult(handler.List(EndpointSupport.ActorId(http), organizationId)))
            .WithName("PlatformListOrganizationAdministrators")
            .WithSummary("Lists the Organization Administrators of one organization.")
            .Produces<IReadOnlyList<OrganizationAdministratorResponse>>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        organizations.MapPut("/{organizationId}/administrators/{userId}", (HttpContext http, string organizationId, string userId, OrganizationAdministratorHandler handler)
                => EndpointSupport.ToNoContent(
                    handler.Assign(EndpointSupport.ActorId(http), organizationId, userId, EndpointSupport.CorrelationId(http))))
            .WithName("PlatformAssignOrganizationAdministrator")
            .WithSummary("Appoints an existing organization member as an Organization Administrator.")
            .WithDescription(
                "Platform authority only. This is deliberately not an ordinary group operation: the " +
                "`access` product is refused to organization administrators, so this is the only route " +
                "to administrative authority, and an organization administrator cannot appoint another.\n\n" +
                "**Identity boundary.** The user must already exist and already hold an active membership " +
                "of the organization. Users and memberships are owned by the identity system; this API " +
                "reads them and never creates them.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        organizations.MapDelete("/{organizationId}/administrators/{userId}", (HttpContext http, string organizationId, string userId, OrganizationAdministratorHandler handler)
                => EndpointSupport.ToNoContent(
                    handler.Revoke(EndpointSupport.ActorId(http), organizationId, userId, EndpointSupport.CorrelationId(http))))
            .WithName("PlatformRevokeOrganizationAdministrator")
            .WithSummary("Revokes Organization Administrator authority from a user.")
            .WithDescription(
                "Removes the membership only. The administrator group, its assignment and the role stay, " +
                "because the organization's other administrators hold their access through them.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        // ---- Default Role templates ---------------------------------------------------------------

        var templates = endpoints
            .MapGroup(Prefix + "/role-templates")
            .WithTags("Platform / Default Role Templates")
            .RequireAuthorization();

        templates.MapGet("/", (HttpContext http, string? productId, RoleTemplateHandler handler)
                => EndpointSupport.ToResult(handler.List(EndpointSupport.ActorId(http), productId)))
            .WithName("PlatformListRoleTemplates")
            .WithSummary("Lists the global Default Role catalogue, optionally filtered by product.")
            .WithDescription(
                "A template is configuration, not an authorization role: no group can reference one and " +
                "the engine never reads one. Templates are copied into organization-owned roles when a " +
                "product is enabled.")
            .Produces<IReadOnlyList<RoleTemplateResponse>>()
            .Produces(StatusCodes.Status403Forbidden);

        templates.MapGet("/{templateRoleId}", (HttpContext http, string templateRoleId, RoleTemplateHandler handler)
                => EndpointSupport.ToResult(handler.Get(EndpointSupport.ActorId(http), templateRoleId)))
            .WithName("PlatformGetRoleTemplate")
            .WithSummary("Gets one Default Role template with its permission set.")
            .Produces<RoleTemplateResponse>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        templates.MapPut("/{templateRoleId}/permissions", (HttpContext http, string templateRoleId, SetRoleTemplatePermissionsRequest body, RoleTemplateHandler handler)
                => EndpointSupport.ToResult(
                    handler.SetPermissions(EndpointSupport.ActorId(http), templateRoleId, body, EndpointSupport.CorrelationId(http))))
            .WithName("PlatformSetRoleTemplatePermissions")
            .WithSummary("Replaces a Default Role template's permission set.")
            .WithDescription(
                "Affects what the **next** organization receives when the product is enabled for it. " +
                "Organizations that already hold a role provisioned from this template are deliberately " +
                "left alone — propagating would reach across every tenant at once, which is the behaviour " +
                "the organization-owned role model exists to prevent.\n\n" +
                "Keys are validated against the template's own product catalog; nothing here can mint one.")
            .Produces<RoleTemplateResponse>()
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        // ---- audit across organizations --------------------------------------------------------

        endpoints.MapGet(Prefix + "/audit", (HttpContext http, string? organizationId, string? productId, int? take, PlatformAuditHandler handler)
                => EndpointSupport.ToResult(handler.List(EndpointSupport.ActorId(http), organizationId, productId, take)))
            .WithTags("Platform / Audit")
            .RequireAuthorization()
            .WithName("PlatformListAudit")
            .WithSummary("Reads the administrative history across every organization.")
            .WithDescription(
                "The organization-scoped `/api/access-management/audit/list` is unchanged and still shows " +
                "an administrator only their own organization. A platform change is filed against the " +
                "organization it targets, so it appears in both.")
            .Produces<IReadOnlyList<AuditRecordResponse>>()
            .Produces(StatusCodes.Status403Forbidden);

        return endpoints;
    }
}
