namespace Nebi.AccessManagement.Tikito.Core.Application.Abstractions;

/// <summary>
/// The administrative permission keys Tikito requires an actor to hold.
/// </summary>
/// <remarks>
/// <para>
/// These keys belong to the platform's <c>access</c> product, which is an ordinary product in the
/// catalogue: administrative rights are grantable, revocable and auditable through the same
/// mechanism as everything else. The platform seeds and provisions them.
/// </para>
/// <para>
/// Tikito names the ones it checks here, in its own assembly, so that this module can be read,
/// built and shipped without the platform's. The strings have to agree with the platform's
/// catalogue; a key named here that the configuration does not carry would refuse every call,
/// which the first administrative request makes visible.
/// </para>
/// </remarks>
internal static class AdministrativePermissions
{
    /// <summary>The product that owns the administrative permission keys.</summary>
    public const string AccessProductId = "access";

    public const string DirectoryRead = "access.directory.read";
    public const string GroupManage = "access.group.manage";
    public const string RoleManage = "access.role.manage";
    public const string PermissionManage = "access.permission.manage";
    public const string AssignmentManage = "access.assignment.manage";
    public const string ScopeManage = "access.scope.manage";
    public const string AuditRead = "access.audit.read";
}
