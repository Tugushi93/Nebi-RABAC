using Nebi.AccessManagement.CRM.Core.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nebi.AccessManagement.CRM.Core.Application;
using Nebi.AccessManagement.CRM.Core.Application.Features.Assignments;
using Nebi.AccessManagement.CRM.Core.Application.Features.Assignments.CreateAssignment;
using Nebi.AccessManagement.CRM.Core.Application.Features.Assignments.RemoveAssignment;
using Nebi.AccessManagement.CRM.Core.Application.Features.Audit;
using Nebi.AccessManagement.CRM.Core.Application.Features.Audit.GetAudit;
using Nebi.AccessManagement.CRM.Core.Application.Features.GroupMembers;
using Nebi.AccessManagement.CRM.Core.Application.Features.GroupMembers.AddGroupMember;
using Nebi.AccessManagement.CRM.Core.Application.Features.GroupMembers.GetGroupMembers;
using Nebi.AccessManagement.CRM.Core.Application.Features.GroupMembers.RemoveGroupMember;
using Nebi.AccessManagement.CRM.Core.Application.Features.Groups;
using Nebi.AccessManagement.CRM.Core.Application.Features.Groups.CreateGroup;
using Nebi.AccessManagement.CRM.Core.Application.Features.Groups.DeleteGroup;
using Nebi.AccessManagement.CRM.Core.Application.Features.Groups.GetGroup;
using Nebi.AccessManagement.CRM.Core.Application.Features.Groups.GetGroups;
using Nebi.AccessManagement.CRM.Core.Application.Features.Groups.UpdateGroup;
using Nebi.AccessManagement.CRM.Core.Application.Features.Permissions;
using Nebi.AccessManagement.CRM.Core.Application.Features.Permissions.AddRolePermission;
using Nebi.AccessManagement.CRM.Core.Application.Features.Permissions.GetPermissions;
using Nebi.AccessManagement.CRM.Core.Application.Features.Permissions.RemoveRolePermission;
using Nebi.AccessManagement.CRM.Core.Application.Features.Roles;
using Nebi.AccessManagement.CRM.Core.Application.Features.Roles.CreateRole;
using Nebi.AccessManagement.CRM.Core.Application.Features.Roles.DeleteRole;
using Nebi.AccessManagement.CRM.Core.Application.Features.Roles.GetRole;
using Nebi.AccessManagement.CRM.Core.Application.Features.Roles.GetRoles;
using Nebi.AccessManagement.CRM.Core.Application.Features.Roles.UpdateRole;
using Nebi.AccessManagement.CRM.Core.Application.Features.Users;
using Nebi.AccessManagement.CRM.Core.Application.Features.Users.GetUserAccess;
using Nebi.AccessManagement.CRM.Core.Application.Features.Users.GetUsers;

namespace Nebi.AccessManagement.CRM.Presentation.Controllers;

/// <summary>
/// The CRM access configuration API.
/// </summary>
/// <remarks>
/// <para>
/// One controller for the product, with its operations grouped by what they configure. The
/// product is in the route, not in a query parameter and not in a body: every action here calls
/// a CRM handler and there is no input a caller could set to reach another product.
/// </para>
/// <para>
/// CRM is Standard RBAC. There is no scope surface here at all, which is why the Scopes
/// region is absent rather than present and refusing: an operation a product does not have should
/// not appear in its API.
/// </para>
/// <para>
/// The controller is thin by construction. It binds the request, takes the actor from the
/// authenticated principal, calls one handler and maps the outcome. It reads no store, makes no
/// authorization decision and holds no business rule; the handler does all three, so an action
/// added without a guard is not a thing that can happen.
/// </para>
/// <para>
/// Handlers are injected per action rather than through the constructor. A constructor listing
/// twenty-one handlers would build all of them for a request that uses one.
/// </para>
/// </remarks>
[ApiController]
[Authorize(Policy = "AccessManagementSession")]
[Route("api/access-management/crm")]
[Tags("Access Management / CRM")]
public sealed class CRMController : ControllerBase
{
    /// <summary>
    /// What this request runs as.
    /// </summary>
    /// <remarks>
    /// The organization is untrusted input: it says which context the caller wants to act in, and
    /// whether they may is decided by the guard inside the handler. The actor is not input at
    /// all, and the product is not input either.
    /// </remarks>
    private CrmRequestContext Context(string organizationId)
        => new(this.ActorId(), organizationId, this.CorrelationId(), this.AssertedOrganizationIds());

    #region Groups

    /// <summary>Lists the CRM groups of one organization.</summary>
    /// <remarks>Requires **access.directory.read** in the organization named by the query.</remarks>
    [HttpGet("groups", Name = "CrmGetGroups")]
    [ProducesResponseType<IReadOnlyList<GroupResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetGroups(
        [FromQuery] string organizationId,
        [FromServices] GetGroupsHandler handler)
        => this.ToResult(handler.Handle(Context(organizationId)));

    /// <summary>Gets one CRM group with its members and assigned roles.</summary>
    [HttpGet("groups/{groupId}", Name = "CrmGetGroup")]
    [ProducesResponseType<GroupResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetGroup(
        [FromRoute] string groupId,
        [FromQuery] string organizationId,
        [FromServices] GetGroupHandler handler)
        => this.ToResult(handler.Handle(Context(organizationId), groupId));

    /// <summary>Creates a CRM group.</summary>
    /// <remarks>Requires **access.group.manage** in the target organization.</remarks>
    [HttpPost("groups", Name = "CrmCreateGroup")]
    [ProducesResponseType<GroupResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public IActionResult CreateGroup(
        [FromQuery] string organizationId,
        [FromBody] CreateGroupCommand command,
        [FromServices] CreateGroupHandler handler)
        => this.ToCreated(handler.Handle(Context(organizationId), command), "/api/access-management/crm/groups");

    /// <summary>Renames a CRM group. Renaming changes no access.</summary>
    [HttpPut("groups/{groupId}", Name = "CrmUpdateGroup")]
    [ProducesResponseType<GroupResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult UpdateGroup(
        [FromRoute] string groupId,
        [FromQuery] string organizationId,
        [FromBody] UpdateGroupCommand command,
        [FromServices] UpdateGroupHandler handler)
        => this.ToResult(handler.Handle(Context(organizationId), groupId, command));

    /// <summary>Deletes a CRM group, its memberships and its assignments.</summary>
    /// <remarks>
    /// Cascades to the memberships, assignments and assignment scope rows that only existed
    /// because of the group, in one commit. The audit record keeps the group name.
    /// </remarks>
    [HttpDelete("groups/{groupId}", Name = "CrmDeleteGroup")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult DeleteGroup(
        [FromRoute] string groupId,
        [FromQuery] string organizationId,
        [FromServices] DeleteGroupHandler handler)
        => this.ToNoContent(handler.Handle(Context(organizationId), groupId));

    #endregion

    #region Group Members

    /// <summary>Lists the members of a CRM group.</summary>
    /// <remarks>
    /// Requires **access.directory.read**. Seeing who holds access and deciding who holds it are
    /// different rights.
    /// </remarks>
    [HttpGet("groups/{groupId}/members", Name = "CrmGetGroupMembers")]
    [ProducesResponseType<IReadOnlyList<GroupMemberResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetGroupMembers(
        [FromRoute] string groupId,
        [FromQuery] string organizationId,
        [FromServices] GetGroupMembersHandler handler)
        => this.ToResult(handler.Handle(Context(organizationId), groupId));

    /// <summary>Adds a user to a CRM group.</summary>
    /// <remarks>
    /// Requires **access.group.manage**. An administrator cannot add themselves: granting
    /// yourself what a group holds turns the right to administer access into the right to hold
    /// it. The change takes effect on the next decision; no token is reissued.
    /// </remarks>
    [HttpPut("groups/{groupId}/members/{userId}", Name = "CrmAddGroupMember")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public IActionResult AddGroupMember(
        [FromRoute] string groupId,
        [FromRoute] string userId,
        [FromQuery] string organizationId,
        [FromServices] AddGroupMemberHandler handler)
        => this.ToNoContent(handler.Handle(Context(organizationId), groupId, userId));

    /// <summary>Removes a user from a CRM group.</summary>
    /// <remarks>
    /// Revocation is immediate: the next decision reads the published configuration, in which
    /// this user no longer reaches the assignments of this group.
    /// </remarks>
    [HttpDelete("groups/{groupId}/members/{userId}", Name = "CrmRemoveGroupMember")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult RemoveGroupMember(
        [FromRoute] string groupId,
        [FromRoute] string userId,
        [FromQuery] string organizationId,
        [FromServices] RemoveGroupMemberHandler handler)
        => this.ToNoContent(handler.Handle(Context(organizationId), groupId, userId));

    #endregion

    #region Roles

    /// <summary>Lists the CRM roles of one organization.</summary>
    [HttpGet("roles", Name = "CrmGetRoles")]
    [ProducesResponseType<IReadOnlyList<RoleResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetRoles(
        [FromQuery] string organizationId,
        [FromServices] GetRolesHandler handler)
        => this.ToResult(handler.Handle(Context(organizationId)));

    /// <summary>Gets one CRM role with the permission keys it carries.</summary>
    [HttpGet("roles/{roleId}", Name = "CrmGetRole")]
    [ProducesResponseType<RoleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetRole(
        [FromRoute] string roleId,
        [FromQuery] string organizationId,
        [FromServices] GetRoleHandler handler)
        => this.ToResult(handler.Handle(Context(organizationId), roleId));

    /// <summary>Creates a Custom CRM role.</summary>
    /// <remarks>Requires **access.role.manage**.</remarks>
    [HttpPost("roles", Name = "CrmCreateRole")]
    [ProducesResponseType<RoleResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public IActionResult CreateRole(
        [FromQuery] string organizationId,
        [FromBody] CreateRoleCommand command,
        [FromServices] CreateRoleHandler handler)
        => this.ToCreated(handler.Handle(Context(organizationId), command), "/api/access-management/crm/roles");

    /// <summary>Renames a CRM role.</summary>
    [HttpPut("roles/{roleId}", Name = "CrmUpdateRole")]
    [ProducesResponseType<RoleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult UpdateRole(
        [FromRoute] string roleId,
        [FromQuery] string organizationId,
        [FromBody] UpdateRoleCommand command,
        [FromServices] UpdateRoleHandler handler)
        => this.ToResult(handler.Handle(Context(organizationId), roleId, command));

    /// <summary>Deletes a Custom CRM role that no group holds.</summary>
    /// <remarks>
    /// A role still assigned to a group is refused rather than cascaded, and a Default role
    /// cannot be deleted at all.
    /// </remarks>
    [HttpDelete("roles/{roleId}", Name = "CrmDeleteRole")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public IActionResult DeleteRole(
        [FromRoute] string roleId,
        [FromQuery] string organizationId,
        [FromServices] DeleteRoleHandler handler)
        => this.ToNoContent(handler.Handle(Context(organizationId), roleId));

    #endregion

    #region Permissions

    /// <summary>The CRM permission catalogue.</summary>
    /// <remarks>Read only. No endpoint creates a permission; keys are declared in CRM code.</remarks>
    [HttpGet("permissions", Name = "CrmGetPermissions")]
    [ProducesResponseType<IReadOnlyList<PermissionResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetPermissions(
        [FromQuery] string organizationId,
        [FromServices] GetPermissionsHandler handler)
        => this.ToResult(handler.Handle(Context(organizationId)));

    /// <summary>Attaches a CRM permission key to a CRM role.</summary>
    [HttpPut("roles/{roleId}/permissions/{permissionKey}", Name = "CrmAddRolePermission")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public IActionResult AddRolePermission(
        [FromRoute] string roleId,
        [FromRoute] string permissionKey,
        [FromQuery] string organizationId,
        [FromServices] AddRolePermissionHandler handler)
        => this.ToNoContent(handler.Handle(Context(organizationId), roleId, permissionKey));

    /// <summary>Takes a permission key off a CRM role.</summary>
    [HttpDelete("roles/{roleId}/permissions/{permissionKey}", Name = "CrmRemoveRolePermission")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult RemoveRolePermission(
        [FromRoute] string roleId,
        [FromRoute] string permissionKey,
        [FromQuery] string organizationId,
        [FromServices] RemoveRolePermissionHandler handler)
        => this.ToNoContent(handler.Handle(Context(organizationId), roleId, permissionKey));

    #endregion

    #region Assignments

    /// <summary>Assigns a CRM role to a CRM group.</summary>
    /// <remarks>
    /// The assignment is the unit that grants access. An administrator cannot assign a role to a
    /// group they belong to.
    /// </remarks>
    [HttpPut("groups/{groupId}/roles/{roleId}", Name = "CrmCreateAssignment")]
    [ProducesResponseType<AssignmentResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public IActionResult CreateAssignment(
        [FromRoute] string groupId,
        [FromRoute] string roleId,
        [FromQuery] string organizationId,
        [FromQuery] string? assignmentId,
        [FromServices] CreateAssignmentHandler handler)
        => this.ToCreated(
            handler.Handle(Context(organizationId), groupId, new CreateAssignmentCommand(roleId, assignmentId)),
            "/api/access-management/crm/groups/" + groupId + "/roles");

    /// <summary>Removes a CRM assignment.</summary>
    [HttpDelete("groups/{groupId}/roles/{roleId}", Name = "CrmRemoveAssignment")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult RemoveAssignment(
        [FromRoute] string groupId,
        [FromRoute] string roleId,
        [FromQuery] string organizationId,
        [FromServices] RemoveAssignmentHandler handler)
        => this.ToNoContent(handler.Handle(Context(organizationId), groupId, roleId));

    #endregion

    #region Users

    /// <summary>The users who reach CRM in this organization, and the groups that put them there.</summary>
    [HttpGet("users", Name = "CrmGetUsers")]
    [ProducesResponseType<IReadOnlyList<ProductUserResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetUsers(
        [FromQuery] string organizationId,
        [FromServices] GetUsersHandler handler)
        => this.ToResult(handler.Handle(Context(organizationId)));

    /// <summary>What one user has configured in CRM here, and what of it currently works.</summary>
    /// <remarks>
    /// A read for humans, not an authorization check. A scope-bearing key in the effective list
    /// says a reach is configured for it, never that every target is within that reach.
    /// </remarks>
    [HttpGet("users/{userId}/access", Name = "CrmGetUserAccess")]
    [ProducesResponseType<UserAccessResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetUserAccess(
        [FromRoute] string userId,
        [FromQuery] string organizationId,
        [FromServices] GetUserAccessHandler handler)
        => this.ToResult(handler.Handle(Context(organizationId), userId));

    #endregion

    #region Audit

    /// <summary>The CRM administrative change history for one organization.</summary>
    /// <remarks>Requires **access.audit.read**. Newest first.</remarks>
    [HttpGet("audit", Name = "CrmGetAudit")]
    [ProducesResponseType<IReadOnlyList<AuditRecordResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetAudit(
        [FromQuery] string organizationId,
        [FromQuery] int? take,
        [FromServices] GetAuditHandler handler)
        => this.ToResult(handler.Handle(Context(organizationId), new GetAuditQuery(take)));

    #endregion
}
