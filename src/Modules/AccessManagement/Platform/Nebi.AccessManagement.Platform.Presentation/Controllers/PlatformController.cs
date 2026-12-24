using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nebi.AccessManagement.Platform.Core.Application.Features.Audit;
using Nebi.AccessManagement.Platform.Core.Application.Features.Audit.GetPlatformAudit;
using Nebi.AccessManagement.Platform.Core.Application.Features.Context;
using Nebi.AccessManagement.Platform.Core.Application.Features.Context.GetAccessManagementContext;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationAdministrators;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationAdministrators.AssignOrganizationAdministrator;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationAdministrators.GetOrganizationAdministrators;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationAdministrators.RevokeOrganizationAdministrator;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationProducts;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationProducts.DisableOrganizationProduct;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationProducts.EnableOrganizationProduct;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationProducts.GetOrganizationProducts;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.CreateOrganization;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.GetAdministrableOrganizations;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.GetOrganization;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.GetOrganizations;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.RenameOrganization;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.SetOrganizationStatus;
using Nebi.AccessManagement.Platform.Core.Application.Features.Products;
using Nebi.AccessManagement.Platform.Core.Application.Features.Products.GetProduct;
using Nebi.AccessManagement.Platform.Core.Application.Features.Products.GetProducts;
using Nebi.AccessManagement.Platform.Core.Application.Features.RoleTemplates;
using Nebi.AccessManagement.Platform.Core.Application.Features.RoleTemplates.GetRoleTemplate;
using Nebi.AccessManagement.Platform.Core.Application.Features.RoleTemplates.GetRoleTemplates;
using Nebi.AccessManagement.Platform.Core.Application.Features.RoleTemplates.SetRoleTemplatePermissions;

namespace Nebi.AccessManagement.Platform.Presentation.Controllers;

/// <summary>
/// The cross-product administrative API.
/// </summary>
/// <remarks>
/// <para>
/// Everything here is about more than one product, or about none: which organizations exist,
/// which products each may use, who administers it, what the Default Role catalogue says, and
/// what the signed-in administrator may do anywhere. None of it belongs under a product prefix,
/// and none of it names a concrete product in code.
/// </para>
/// <para>
/// The routes are deliberately not uniform. <c>GET /api/access-management/context</c> is the
/// frontend initialization read and keeps the path a client already calls; the organization and
/// product catalogue reads sit beside it because an organization administrator uses them; the
/// <c>/api/platform</c> operations are platform-authority-only and keep their own prefix so that
/// the tier is visible in the URL. Absolute route templates say so explicitly rather than
/// inheriting a controller prefix that would be wrong for most of them.
/// </para>
/// </remarks>
[ApiController]
[Authorize]
[Tags("Access Management / Platform")]
public sealed class PlatformController : ControllerBase
{
    #region Context

    /// <summary>
    /// What the authenticated administrator may administer, and where.
    /// </summary>
    /// <remarks>
    /// One request, one consistent snapshot, no product in the token. A client renders its
    /// navigation from the products in the response and enables or hides each administrative
    /// action from that product capabilities, so it never has to know which product is the
    /// scoped one. This describes what the caller may do; it is not permission to do it, and
    /// every management endpoint re-checks the same rules for itself.
    /// </remarks>
    [HttpGet("/api/access-management/context", Name = "GetAccessManagementContext")]
    [ProducesResponseType<AccessManagementContextResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetContext(
        [FromQuery] string? organizationId,
        [FromServices] GetAccessManagementContextHandler handler)
        => this.ToResult(handler.Handle(new AccessManagementContextQuery(
            this.ActorId(),
            this.AssertedOrganizationIds(),
            organizationId,
            this.CorrelationId())));

    #endregion

    #region Organizations

    /// <summary>The organizations the caller can administer.</summary>
    /// <remarks>
    /// Filtered to the organizations where the actor actually holds the directory read
    /// permission, so an administrator of one organization cannot enumerate the others.
    /// </remarks>
    [HttpGet("/api/access-management/organizations", Name = "GetAdministrableOrganizations")]
    [ProducesResponseType<IReadOnlyList<OrganizationResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult GetAdministrableOrganizations(
        [FromServices] GetAdministrableOrganizationsHandler handler)
        => this.ToResult(handler.Handle(this.ActorId()));

    /// <summary>Every organization on the platform. Platform authority only.</summary>
    [HttpGet("/api/platform/organizations", Name = "GetOrganizations")]
    [ProducesResponseType<IReadOnlyList<PlatformOrganizationResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public IActionResult GetOrganizations([FromServices] GetOrganizationsHandler handler)
        => this.ToResult(handler.Handle(this.ActorId()));

    /// <summary>One organization, with its enabled products and its administrators.</summary>
    [HttpGet("/api/platform/organizations/{organizationId}", Name = "GetOrganization")]
    [ProducesResponseType<PlatformOrganizationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetOrganization(
        [FromRoute] string organizationId,
        [FromServices] GetOrganizationHandler handler)
        => this.ToResult(handler.Handle(this.ActorId(), organizationId));

    /// <summary>Registers an organization and makes it administrable in the same commit.</summary>
    [HttpPost("/api/platform/organizations", Name = "CreateOrganization")]
    [ProducesResponseType<PlatformOrganizationResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public IActionResult CreateOrganization(
        [FromBody] CreateOrganizationCommand command,
        [FromServices] CreateOrganizationHandler handler)
        => this.ToCreated(
            handler.Handle(this.ActorId(), command, this.CorrelationId()),
            "/api/platform/organizations");

    /// <summary>Renames an organization. Renaming changes no access.</summary>
    [HttpPut("/api/platform/organizations/{organizationId}", Name = "RenameOrganization")]
    [ProducesResponseType<PlatformOrganizationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult RenameOrganization(
        [FromRoute] string organizationId,
        [FromBody] RenameOrganizationCommand command,
        [FromServices] RenameOrganizationHandler handler)
        => this.ToResult(handler.Handle(this.ActorId(), organizationId, command, this.CorrelationId()));

    /// <summary>Enables or disables an organization.</summary>
    /// <remarks>
    /// Disabling denies every decision in it immediately and deletes nothing, so enabling it
    /// again restores exactly the access that was configured.
    /// </remarks>
    [HttpPut("/api/platform/organizations/{organizationId}/status", Name = "SetOrganizationStatus")]
    [ProducesResponseType<PlatformOrganizationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult SetOrganizationStatus(
        [FromRoute] string organizationId,
        [FromBody] SetOrganizationStatusCommand command,
        [FromServices] SetOrganizationStatusHandler handler)
        => this.ToResult(handler.Handle(this.ActorId(), organizationId, command, this.CorrelationId()));

    #endregion

    #region Organization Products

    /// <summary>Which products one organization may use.</summary>
    [HttpGet("/api/platform/organizations/{organizationId}/products", Name = "GetOrganizationProducts")]
    [ProducesResponseType<IReadOnlyList<OrganizationProductResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetOrganizationProducts(
        [FromRoute] string organizationId,
        [FromServices] GetOrganizationProductsHandler handler)
        => this.ToResult(handler.Handle(this.ActorId(), organizationId));

    /// <summary>Gives an organization a product, provisioning its Default roles in the same commit.</summary>
    [HttpPut("/api/platform/organizations/{organizationId}/products/{productId}", Name = "EnableOrganizationProduct")]
    [ProducesResponseType<OrganizationProductResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult EnableOrganizationProduct(
        [FromRoute] string organizationId,
        [FromRoute] string productId,
        [FromServices] EnableOrganizationProductHandler handler)
        => this.ToResult(handler.Handle(this.ActorId(), organizationId, productId, this.CorrelationId()));

    /// <summary>Takes a product away from an organization. Nothing is deleted.</summary>
    [HttpDelete("/api/platform/organizations/{organizationId}/products/{productId}", Name = "DisableOrganizationProduct")]
    [ProducesResponseType<OrganizationProductResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult DisableOrganizationProduct(
        [FromRoute] string organizationId,
        [FromRoute] string productId,
        [FromServices] DisableOrganizationProductHandler handler)
        => this.ToResult(handler.Handle(this.ActorId(), organizationId, productId, this.CorrelationId()));

    #endregion

    #region Organization Administrators

    /// <summary>Who administers one organization.</summary>
    [HttpGet("/api/platform/organizations/{organizationId}/administrators", Name = "GetOrganizationAdministrators")]
    [ProducesResponseType<IReadOnlyList<OrganizationAdministratorResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetOrganizationAdministrators(
        [FromRoute] string organizationId,
        [FromServices] GetOrganizationAdministratorsHandler handler)
        => this.ToResult(handler.Handle(this.ActorId(), organizationId));

    /// <summary>Appoints an Organization Administrator.</summary>
    /// <remarks>
    /// Requires an existing user with an existing active membership. This does not create users
    /// and does not create organization membership: both are owned by the identity system.
    /// </remarks>
    [HttpPut("/api/platform/organizations/{organizationId}/administrators/{userId}", Name = "AssignOrganizationAdministrator")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public IActionResult AssignOrganizationAdministrator(
        [FromRoute] string organizationId,
        [FromRoute] string userId,
        [FromServices] AssignOrganizationAdministratorHandler handler)
        => this.ToNoContent(handler.Handle(this.ActorId(), organizationId, userId, this.CorrelationId()));

    /// <summary>Removes somebody Organization Administrator authority.</summary>
    [HttpDelete("/api/platform/organizations/{organizationId}/administrators/{userId}", Name = "RevokeOrganizationAdministrator")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult RevokeOrganizationAdministrator(
        [FromRoute] string organizationId,
        [FromRoute] string userId,
        [FromServices] RevokeOrganizationAdministratorHandler handler)
        => this.ToNoContent(handler.Handle(this.ActorId(), organizationId, userId, this.CorrelationId()));

    #endregion

    #region Products

    /// <summary>The product catalogue.</summary>
    /// <remarks>
    /// Requires the directory read permission in the organization being asked about, so the
    /// catalogue is not an open list for any authenticated caller.
    /// </remarks>
    [HttpGet("/api/access-management/products", Name = "GetProducts")]
    [ProducesResponseType<IReadOnlyList<ProductResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public IActionResult GetProducts(
        [FromQuery] string organizationId,
        [FromServices] GetProductsHandler handler)
        => this.ToResult(handler.Handle(this.ActorId(), organizationId));

    /// <summary>One product catalogue entry, and whether the proxy routes it.</summary>
    [HttpGet("/api/access-management/products/{productId}", Name = "GetProduct")]
    [ProducesResponseType<ProductResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetProduct(
        [FromRoute] string productId,
        [FromQuery] string organizationId,
        [FromServices] GetProductHandler handler)
        => this.ToResult(handler.Handle(this.ActorId(), organizationId, productId));

    #endregion

    #region Role Templates

    /// <summary>The global Default Role catalogue, optionally filtered to one product.</summary>
    [HttpGet("/api/platform/role-templates", Name = "GetRoleTemplates")]
    [ProducesResponseType<IReadOnlyList<RoleTemplateResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public IActionResult GetRoleTemplates(
        [FromQuery] string? productId,
        [FromServices] GetRoleTemplatesHandler handler)
        => this.ToResult(handler.Handle(this.ActorId(), new GetRoleTemplatesQuery(productId)));

    /// <summary>One Default Role template with the permission keys it carries.</summary>
    [HttpGet("/api/platform/role-templates/{templateRoleId}", Name = "GetRoleTemplate")]
    [ProducesResponseType<RoleTemplateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetRoleTemplate(
        [FromRoute] string templateRoleId,
        [FromServices] GetRoleTemplateHandler handler)
        => this.ToResult(handler.Handle(this.ActorId(), templateRoleId));

    /// <summary>Replaces a template permission set.</summary>
    /// <remarks>
    /// Existing organization roles provisioned from this template are deliberately left alone.
    /// Editing a template changes what the next organization is given.
    /// </remarks>
    [HttpPut("/api/platform/role-templates/{templateRoleId}/permissions", Name = "SetRoleTemplatePermissions")]
    [ProducesResponseType<RoleTemplateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult SetRoleTemplatePermissions(
        [FromRoute] string templateRoleId,
        [FromBody] SetRoleTemplatePermissionsCommand command,
        [FromServices] SetRoleTemplatePermissionsHandler handler)
        => this.ToResult(handler.Handle(this.ActorId(), templateRoleId, command, this.CorrelationId()));

    #endregion

    #region Audit

    /// <summary>The administrative history across every organization. Platform authority only.</summary>
    /// <remarks>
    /// The product-scoped audit stays as it is: an organization administrator reads their own
    /// organization and nothing else. This is the view that can answer "who changed what,
    /// anywhere", including the platform operations that have no acting organization of their own.
    /// </remarks>
    [HttpGet("/api/platform/audit", Name = "GetPlatformAudit")]
    [ProducesResponseType<IReadOnlyList<PlatformAuditRecordResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public IActionResult GetPlatformAudit(
        [FromQuery] string? organizationId,
        [FromQuery] string? productId,
        [FromQuery] int? take,
        [FromServices] GetPlatformAuditHandler handler)
        => this.ToResult(handler.Handle(this.ActorId(), new GetPlatformAuditQuery(organizationId, productId, take)));

    #endregion
}
