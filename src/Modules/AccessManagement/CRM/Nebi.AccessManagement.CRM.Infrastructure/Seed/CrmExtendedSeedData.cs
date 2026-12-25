using Nebi.AccessManagement.CRM.Core.Domain.Catalog;
using Nebi.AccessManagement.MockData.Development;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using static Nebi.AccessManagement.CRM.Core.Domain.Catalog.CrmPermissionCatalog;
using static Nebi.AccessManagement.MockData.Development.ExtendedDirectory;

namespace Nebi.AccessManagement.CRM.Infrastructure.Seed;

/// <summary>
/// CRM's part of the <see cref="SeedProfile.Extended"/> dataset: subscriptions for Nebi Azerbaijan
/// and Nebi Turkey, a previously active and now disabled subscription for Nebi Armenia (with its
/// retained Default roles), Default and organization-local custom roles, and the groups that give
/// the representative users their CRM access — including Scenario H's two independent assignments
/// carrying the same key.
/// </summary>
public static class CrmExtendedSeedData
{
    public const string ProductId = CrmSeedData.ProductId;

    private const string A = OrgA;
    private const string B = OrgB;
    private const string AM = OrgArmenia;
    private const string AZ = OrgAzerbaijan;
    private const string TR = OrgTurkey;

    private static string Suffix(string organizationId) => organizationId["org-".Length..];

    private static string RoleId(string organizationId, string slug) => $"role-{Suffix(organizationId)}-crm-{slug}";

    public static IReadOnlyList<OrganizationProduct> OrganizationProducts =>
    [
        new OrganizationProduct(AZ, ProductId, EntityStatus.Active),
        new OrganizationProduct(TR, ProductId, EntityStatus.Active),
        // Previously active: the roles below it are kept, the decisions are refused.
        new OrganizationProduct(AM, ProductId, EntityStatus.Disabled)
    ];

    private static readonly (string Template, string Slug, string Name)[] Defaults =
    [
        (CrmDefaultRoleTemplates.Administrator, "administrator", "CRM Administrator"),
        (CrmDefaultRoleTemplates.Operator, "operator", "CRM Operator")
    ];

    private static readonly string[] CustomRoleOrganizations = [A, B, AZ, TR];

    private static readonly (string Slug, string Name, string[] Keys)[] CustomRoles =
    [
        ("customer-viewer", "Customer Viewer", [CustomerList, CustomerRead]),
        ("customer-operator", "Customer Operator", [CustomerList, CustomerRead, CustomerCreate, CustomerUpdate]),
        ("customer-administrator", "Customer Administrator", [CustomerList, CustomerRead, CustomerCreate, CustomerUpdate])
    ];

    public static IReadOnlyList<Role> Roles =>
    [
        .. new[] { AZ, TR, AM }.SelectMany(org => Defaults.Select(d => new Role(RoleId(org, d.Slug), d.Name, ProductId, org, RoleType.Default, d.Template))),
        .. CustomRoleOrganizations.SelectMany(org => CustomRoles.Select(role => new Role(RoleId(org, role.Slug), role.Name, ProductId, org)))
    ];

    public static IReadOnlyList<RolePermission> RolePermissions =>
    [
        .. new[] { AZ, TR, AM }.SelectMany(org => CrmSeedData.RoleTemplatePermissions.Select(link =>
            new RolePermission(RoleId(org, Defaults.Single(d => d.Template == link.TemplateRoleId).Slug), link.PermissionKey))),
        .. CustomRoleOrganizations.SelectMany(org => CustomRoles.SelectMany(role => role.Keys.Select(key => new RolePermission(RoleId(org, role.Slug), key))))
    ];

    private sealed record Grant(string GroupId, string GroupName, string OrganizationId, string[] Members, (string RoleId, string AssignmentId)[] Assignments);

    private static IReadOnlyList<Grant> Grants =>
    [
        new("grp-a-customer-viewers", "Customer Viewers (A)", A, [CrmViewerA, ScenarioA, ScenarioH, .. ActiveStaffOf(A).Skip(42).Take(3)], [(RoleId(A, "customer-viewer"), "assignment-a-customer-viewers")]),
        // Scenario H: the same key again through a second, independent group and assignment.
        new("grp-a-customer-readers-second", "Customer Readers, second desk (A)", A, [ScenarioH], [(RoleId(A, "customer-viewer"), "assignment-a-customer-readers-second")]),
        new("grp-a-customer-operators-extended", "Customer Operators (A, extended)", A, [.. ActiveStaffOf(A).Skip(12).Take(4)], [(RoleId(A, "customer-operator"), "assignment-a-customer-operators-extended")]),

        new("grp-b-crm-administrators-extended", "CRM Administrators (B, extended)", B, [ScenarioC], [("role-b-crm-administrator", "assignment-b-crm-administrators-extended")]),
        new("grp-b-customer-operators", "Customer Operators (B)", B, [CrmOperatorB, .. ActiveStaffOf(B).Skip(18).Take(4)], [(RoleId(B, "customer-operator"), "assignment-b-customer-operators")]),
        new("grp-b-customer-viewers", "Customer Viewers (B)", B, [ScenarioG, .. ActiveStaffOf(B).Skip(22).Take(4)], [(RoleId(B, "customer-viewer"), "assignment-b-customer-viewers"), ("role-b-crm-operator", "assignment-b-customer-viewers-operator")]),

        new("grp-az-crm-administrators", "CRM Administrators (AZ)", AZ, [CrmAdministratorAzerbaijan], [(RoleId(AZ, "administrator"), "assignment-az-crm-administrators")]),
        new("grp-az-customer-operators", "Customer Operators (AZ)", AZ, [CrmOperatorAzerbaijan, .. ActiveStaffOf(AZ).Skip(20).Take(2)], [(RoleId(AZ, "customer-operator"), "assignment-az-customer-operators")]),
        new("grp-az-customer-viewers", "Customer Viewers (AZ)", AZ, [.. ActiveStaffOf(AZ).Skip(4).Take(6)], [(RoleId(AZ, "customer-viewer"), "assignment-az-customer-viewers"), (RoleId(AZ, "operator"), "assignment-az-customer-viewers-operator")]),

        new("grp-tr-customer-administrators", "Customer Administrators (TR)", TR, [HrFinanceManagerTurkey], [(RoleId(TR, "customer-administrator"), "assignment-tr-customer-administrators"), (RoleId(TR, "administrator"), "assignment-tr-customer-administrators-default")]),
        new("grp-tr-customer-viewers", "Customer Viewers (TR)", TR, [CrmViewerTurkey, .. ActiveStaffOf(TR).Skip(25).Take(3)], [(RoleId(TR, "customer-viewer"), "assignment-tr-customer-viewers")]),
        new("grp-tr-customer-operators", "Customer Operators (TR)", TR, [CrmOperatorTurkey], [(RoleId(TR, "customer-operator"), "assignment-tr-customer-operators")]),

        // Retained under the disabled Armenian subscription: configured, never effective while it is off.
        new("grp-am-crm-operators", "CRM Operators (AM, retained)", AM, [.. ActiveStaffOf(AM).Skip(20).Take(3)], [(RoleId(AM, "operator"), "assignment-am-crm-operators")])
    ];

    public static IReadOnlyList<Group> Groups => [.. Grants.Select(grant => new Group(grant.GroupId, grant.GroupName, ProductId, grant.OrganizationId))];

    public static IReadOnlyList<GroupMembership> GroupMemberships =>
        [.. Grants.SelectMany(grant => grant.Members.Select(user => new GroupMembership(MembershipId(user, grant.OrganizationId), grant.GroupId)))];

    public static IReadOnlyList<Assignment> Assignments =>
        [.. Grants.SelectMany(grant => grant.Assignments.Select(a => new Assignment(a.AssignmentId, grant.OrganizationId, grant.GroupId, a.RoleId)))];

    public static AccessConfigurationTables Tables => new()
    {
        OrganizationProducts = OrganizationProducts,
        Roles = Roles,
        RolePermissions = RolePermissions,
        Groups = Groups,
        GroupMemberships = GroupMemberships,
        Assignments = Assignments
    };
}
