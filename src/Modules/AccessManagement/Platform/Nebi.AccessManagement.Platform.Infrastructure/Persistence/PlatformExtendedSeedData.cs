using Nebi.AccessManagement.MockData.Development;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using static Nebi.AccessManagement.MockData.Development.ExtendedDirectory;

namespace Nebi.AccessManagement.Platform.Infrastructure.Persistence;

/// <summary>
/// The platform tier's part of the <see cref="SeedProfile.Extended"/> dataset: the three
/// additional organizations, every extended person and membership, the brands, the access
/// product's enablement for every organization, and an Organization Administrator for each new
/// organization (and a retained one for the disabled Nebi Archive).
/// </summary>
/// <remarks>
/// Added on top of <see cref="PlatformSeedData"/>, never instead of it: no Minimal identifier is
/// redefined here. Everything is deterministic.
/// </remarks>
internal static class PlatformExtendedSeedData
{
    private const string Access = PlatformSeedData.AccessProductId;
    private const string AdminTemplate = PlatformSeedData.OrganizationAdministratorTemplate;
    private const string AuditorTemplate = PlatformSeedData.AccessAuditorTemplate;

    /// <summary>The new organizations and who administers each (org-c's administrator is retained).</summary>
    private static readonly (string OrganizationId, string Suffix, string Administrator)[] Administered =
    [
        (OrgArmenia, "am", AdminArmenia),
        (OrgAzerbaijan, "az", AdminAzerbaijan),
        (OrgTurkey, "tr", AdminTurkey),
        (OrgArchive, "c", AdminArchive)
    ];

    public static IReadOnlyList<Organization> Organizations => AdditionalOrganizations;

    public static IReadOnlyList<User> Users => ExtendedDirectory.Users;

    public static IReadOnlyList<OrganizationMembership> OrganizationMemberships => ExtendedDirectory.Memberships;

    /// <summary>The access product is enabled for every organization, the new ones included.</summary>
    public static IReadOnlyList<OrganizationProduct> OrganizationProducts =>
    [
        new OrganizationProduct(OrgArmenia, Access, EntityStatus.Active),
        new OrganizationProduct(OrgAzerbaijan, Access, EntityStatus.Active),
        new OrganizationProduct(OrgTurkey, Access, EntityStatus.Active)
    ];

    public static IReadOnlyList<Role> Roles =>
    [
        .. Administered.SelectMany(o => new[]
        {
            new Role($"role-{o.Suffix}-access-admin", "Organization Administrator", Access, o.OrganizationId, RoleType.Default, AdminTemplate),
            new Role($"role-{o.Suffix}-access-auditor", "Access Auditor", Access, o.OrganizationId, RoleType.Default, AuditorTemplate)
        })
    ];

    public static IReadOnlyList<RolePermission> RolePermissions =>
    [
        .. Administered.SelectMany(o => AdministrativePermissions.All.Select(key => new RolePermission($"role-{o.Suffix}-access-admin", key))),
        .. Administered.SelectMany(o => new[]
        {
            new RolePermission($"role-{o.Suffix}-access-auditor", AdministrativePermissions.DirectoryRead),
            new RolePermission($"role-{o.Suffix}-access-auditor", AdministrativePermissions.AuditRead)
        })
    ];

    public static IReadOnlyList<Group> Groups =>
    [
        .. Administered.Select(o => new Group($"grp-{o.Suffix}-access-managers", $"Access Managers ({o.Suffix.ToUpperInvariant()})", Access, o.OrganizationId)),
        // An auditor group in org-a: reads configuration and history, changes nothing.
        new Group("grp-a-access-auditors", "Access Auditors (A)", Access, OrgA),
        new Group("grp-b-access-auditors", "Access Auditors (B)", Access, OrgB)
    ];

    public static IReadOnlyList<GroupMembership> GroupMemberships =>
    [
        .. Administered.Select(o => new GroupMembership(MembershipId(o.Administrator, o.OrganizationId), $"grp-{o.Suffix}-access-managers")),
        new GroupMembership(MembershipId(ReportingSpecialistA, OrgA), "grp-a-access-auditors"),
        new GroupMembership(MembershipId(ActiveStaffOf(OrgB)[30], OrgB), "grp-b-access-auditors")
    ];

    public static IReadOnlyList<Assignment> Assignments =>
    [
        .. Administered.Select(o => new Assignment($"assignment-{o.Suffix}-access-manager", o.OrganizationId, $"grp-{o.Suffix}-access-managers", $"role-{o.Suffix}-access-admin")),
        new Assignment("assignment-a-access-auditor", OrgA, "grp-a-access-auditors", "role-a-access-auditor"),
        new Assignment("assignment-b-access-auditor", OrgB, "grp-b-access-auditors", "role-b-access-auditor")
    ];

    public static IReadOnlyList<Brand> Brands => ExtendedBrands.Brands;

    public static AccessConfigurationTables Tables => new()
    {
        Organizations = Organizations,
        Users = Users,
        OrganizationMemberships = OrganizationMemberships,
        OrganizationProducts = OrganizationProducts,
        Roles = Roles,
        RolePermissions = RolePermissions,
        Groups = Groups,
        GroupMemberships = GroupMemberships,
        Assignments = Assignments,
        Brands = Brands
    };
}
