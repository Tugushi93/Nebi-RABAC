namespace Nebi.AccessManagement.Platform.Core.Application.Abstractions;

/// <summary>
/// The administrative permission catalogue.
/// </summary>
/// <remarks>
/// <para>
/// These keys belong to the <c>access</c> product, which is an ordinary product in the catalogue.
/// That is what makes administrative rights grantable, revocable and auditable through the same
/// mechanism as everything else, instead of through a parallel privilege system.
/// </para>
/// <para>
/// The platform is the authority for this list: it seeds the access product and provisions the
/// Organization Administrator role from it. Each product module names the keys it requires in a
/// declaration of its own, so that a product can be read without this assembly; the strings have
/// to agree, and the seed is where they are checked against the live configuration.
/// </para>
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
