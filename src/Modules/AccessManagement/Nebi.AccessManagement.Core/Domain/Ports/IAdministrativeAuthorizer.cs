using Nebi.AccessManagement.Core.Application;

namespace Nebi.AccessManagement.Core.Domain.Ports;

/// <summary>
/// Decides whether an actor may perform an administrative operation.
/// </summary>
/// <remarks>
/// <para>
/// The Access Management API is itself protected by the access model it manages: an administrator
/// is a user holding an <c>access.*</c> permission through an ordinary group, role and assignment in
/// the <c>access</c> product. There is no Super Admin bypass and no "authenticated means
/// administrator" shortcut.
/// </para>
/// <para>
/// The implementation calls the Authorization module in process. It must never go out through the
/// Authorization Proxy, which would route an internal administrative check back through the
/// gateway that is itself configured by this module.
/// </para>
/// </remarks>
internal interface IAdministrativeAuthorizer
{
    /// <summary>
    /// Checks one administrative permission in the organization the change targets.
    /// </summary>
    OperationResult Authorize(AdministrativeAction action);
}

/// <param name="TargetProductId">
/// The product whose configuration is being changed. Recorded and validated for existence;
/// per-product delegation of administrative rights is not implemented in this phase. See the
/// delegated administration note in the README.
/// </param>
public sealed record AdministrativeAction(
    string ActorId,
    string OrganizationId,
    string TargetProductId,
    string PermissionKey);

/// <summary>
/// The administrative permission catalog.
/// </summary>
/// <remarks>
/// These keys belong to the <c>access</c> product, which is an ordinary product in the catalog.
/// That is what makes administrative rights grantable, revocable and auditable through the same
/// mechanism as everything else, instead of through a parallel privilege system.
/// </remarks>
public static class AdministrativePermissions
{
    /// <summary>The product that owns the administrative permission keys.</summary>
    public const string AccessProductId = "access";

    /// <summary>
    /// The Default Role template whose holders are Organization Administrators.
    /// </summary>
    /// <remarks>
    /// Named here rather than in the seed because provisioning and the platform API both need to
    /// find an organization administrator role without knowing how the seed chose to identify it.
    /// </remarks>
    public const string OrganizationAdministratorTemplateId = "tmpl-access-organization-administrator";

    public const string DirectoryRead = "access.directory.read";
    public const string GroupManage = "access.group.manage";
    public const string RoleManage = "access.role.manage";
    public const string PermissionManage = "access.permission.manage";
    public const string AssignmentManage = "access.assignment.manage";
    public const string ScopeManage = "access.scope.manage";
    public const string AuditRead = "access.audit.read";

    public static IReadOnlyList<string> All =>
    [
        DirectoryRead,
        GroupManage,
        RoleManage,
        PermissionManage,
        AssignmentManage,
        ScopeManage,
        AuditRead
    ];
}
