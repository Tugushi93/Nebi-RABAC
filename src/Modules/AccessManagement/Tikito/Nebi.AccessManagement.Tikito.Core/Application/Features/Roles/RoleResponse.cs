using Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Roles;

/// <summary>
/// A Tikito role as the Access Management API presents it: a flat list of permission keys, owned by
/// one organization. There is no nesting, by design.
/// </summary>
/// <param name="OrganizationId">
/// The organization that owns this role. Two organizations may hold roles of the same name; they
/// are independent and editing one never touches the other.
/// </param>
/// <param name="RoleType">
/// <c>Default</c> for a role provisioned from a Tikito template when the product was enabled for
/// this organization, <c>Custom</c> for one an administrator created. A Default role permissions
/// may be customised; the role itself cannot be deleted.
/// </param>
/// <param name="TemplateRoleId">
/// The template a Default role came from, or null for a Custom role. Provisioning uses it to find
/// an existing instance instead of creating a second one.
/// </param>
public sealed record RoleResponse(
    string RoleId,
    string Name,
    string ProductId,
    IReadOnlyList<string> PermissionKeys,
    string OrganizationId,
    string RoleType,
    string? TemplateRoleId)
{
    /// <summary>The role as the Tikito API presents it, with its owner and provenance.</summary>
    public static RoleResponse Describe(Role role, IReadOnlyList<string> permissionKeys)
        => new(
            role.RoleId,
            role.Name,
            role.ProductId,
            permissionKeys,
            role.OrganizationId,
            role.RoleType.ToString(),
            role.TemplateRoleId);
}
