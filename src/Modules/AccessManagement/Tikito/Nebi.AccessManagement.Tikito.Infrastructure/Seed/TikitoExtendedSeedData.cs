using Nebi.AccessManagement.MockData.Development;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Tikito.Core.Domain.Catalog;
using static Nebi.AccessManagement.MockData.Development.ExtendedBrands;
using static Nebi.AccessManagement.MockData.Development.ExtendedDirectory;
using static Nebi.AccessManagement.Tikito.Core.Domain.Catalog.TikitoPermissionCatalog;

namespace Nebi.AccessManagement.Tikito.Infrastructure.Seed;

/// <summary>
/// Tikito's part of the <see cref="SeedProfile.Extended"/> dataset: subscriptions for Nebi
/// Azerbaijan, Nebi Turkey and the retained Nebi Archive, brand availability for every brand
/// Tikito was given, Default and organization-local custom roles, and operators whose reaches
/// cover every brand case — one brand, several, the explicit wildcard, a disabled brand, a brand
/// withdrawn from Tikito, and a role with no reach at all.
/// </summary>
/// <remarks>Added on top of <see cref="TikitoSeedData"/>; no Minimal identifier is redefined.</remarks>
public static class TikitoExtendedSeedData
{
    public const string ProductId = TikitoSeedData.ProductId;

    private const string A = OrgA;
    private const string B = OrgB;
    private const string AZ = OrgAzerbaijan;
    private const string TR = OrgTurkey;
    private const string C = OrgArchive;

    private static string Suffix(string organizationId) => organizationId["org-".Length..];

    private static string RoleId(string organizationId, string slug) => $"role-{Suffix(organizationId)}-tikito-{slug}";

    public static IReadOnlyList<OrganizationProduct> OrganizationProducts =>
    [
        new OrganizationProduct(AZ, ProductId, EntityStatus.Active),
        new OrganizationProduct(TR, ProductId, EntityStatus.Active),
        new OrganizationProduct(C, ProductId, EntityStatus.Active)
    ];

    public static IReadOnlyList<OrganizationProductBrand> OrganizationProductBrands
        => AvailabilityRows(ProductId, brand => brand.Tikito);

    private static readonly (string Template, string Slug, string Name)[] Defaults =
    [
        (TikitoDefaultRoleTemplates.Viewer, "viewer", "Tikito Viewer"),
        (TikitoDefaultRoleTemplates.Operator, "operator", "Tikito Operator"),
        (TikitoDefaultRoleTemplates.Manager, "manager", "Tikito Manager"),
        (TikitoDefaultRoleTemplates.Administrator, "administrator", "Tikito Administrator")
    ];

    private static readonly string[] CustomRoleOrganizations = [A, B, AZ, TR];

    private static readonly (string Slug, string Name, string[] Keys)[] CustomRoles =
    [
        ("brand-operator", "Brand Operator", [TicketList, TicketRead, TicketCreate, TicketUpdate, TicketAssign]),
        ("ticket-reviewer", "Ticket Reviewer", [TicketList, TicketRead]),
        ("ticket-supervisor", "Ticket Supervisor", [TicketList, TicketRead, TicketUpdate, TicketAssign, TicketClose, ReportRead]),
        ("ticket-assignment-manager", "Ticket Assignment Manager", [TicketList, TicketRead, TicketAssign]),
        ("ticket-closure-operator", "Ticket Closure Operator", [TicketList, TicketRead, TicketClose])
    ];

    public static IReadOnlyList<Role> Roles =>
    [
        .. new[] { AZ, TR, C }.SelectMany(org => Defaults.Select(d => new Role(RoleId(org, d.Slug), d.Name, ProductId, org, RoleType.Default, d.Template))),
        .. CustomRoleOrganizations.SelectMany(org => CustomRoles.Select(role => new Role(RoleId(org, role.Slug), role.Name, ProductId, org))),
        // Two org-a roles for the narrow brand cases of the brief: create only, delete only.
        new Role(RoleId(A, "ticket-intake"), "Ticket Intake Operator", ProductId, A),
        new Role(RoleId(A, "ticket-deletion"), "Ticket Deletion Operator", ProductId, A),
        new Role(RoleId(A, "ticket-closer"), "Ticket Closer", ProductId, A)
    ];

    public static IReadOnlyList<RolePermission> RolePermissions =>
    [
        .. new[] { AZ, TR, C }.SelectMany(org => TikitoSeedData.RoleTemplatePermissions.Select(link =>
            new RolePermission(RoleId(org, Defaults.Single(d => d.Template == link.TemplateRoleId).Slug), link.PermissionKey))),
        .. CustomRoleOrganizations.SelectMany(org => CustomRoles.SelectMany(role => role.Keys.Select(key => new RolePermission(RoleId(org, role.Slug), key)))),
        new RolePermission(RoleId(A, "ticket-intake"), TicketList),
        new RolePermission(RoleId(A, "ticket-intake"), TicketCreate),
        new RolePermission(RoleId(A, "ticket-deletion"), TicketDelete),
        new RolePermission(RoleId(A, "ticket-closer"), TicketClose),
        // Nebi Turkey's Brand Operator may also close: same name as elsewhere, a different set.
        new RolePermission(RoleId(TR, "brand-operator"), TicketClose)
    ];

    private sealed record Grant(string GroupId, string GroupName, string OrganizationId, string[] Members,
        (string RoleId, string AssignmentId, (ScopeKind Kind, string? Value)[] Scopes)[] Assignments);

    private static (ScopeKind, string?) BrandRow(string id) => (ScopeKind.Brand, id);
    private static readonly (ScopeKind, string?) AllBrands = (ScopeKind.AllBrandsOfOrganization, null);

    private static IReadOnlyList<Grant> Grants =>
    [
        // ---- org-a ----
        new("grp-a-tikito-administrators", "Tikito Administrators (A)", A, [TikitoAdministratorA],
            [("role-a-tikito-administrator", "assignment-a-tikito-administrators", [AllBrands])]),
        new("grp-a-brand-1-operators", "Brand 1 Operators (A)", A, [TikitoOperatorOneBrandA, ScenarioC],
            [(RoleId(A, "brand-operator"), "assignment-a-brand-1-operators", [BrandRow("brand-a-1")])]),
        new("grp-a-multi-brand-operators", "Multi-brand Operators (A)", A, [TikitoOperatorManyBrandsA],
            // Three named brands, one of which (brand-a-6) the platform has disabled: a retained row over an unavailable brand.
            [(RoleId(A, "brand-operator"), "assignment-a-multi-brand-operators", [BrandRow("brand-a-1"), BrandRow(BrandA3), BrandRow(BrandA4), BrandRow(BrandA6)])]),
        new("grp-a-tikito-viewers-extended", "Tikito Viewers (A, extended)", A, [TikitoViewerA, .. ActiveStaffOf(A).Skip(23).Take(6)],
            [("role-a-tikito-viewer", "assignment-a-tikito-viewers-extended", [AllBrands])]),
        new("grp-a-tikito-unscoped-operators", "Operators without reach (A)", A, [TikitoNoScopeA],
            [("role-a-tikito-operator", "assignment-a-tikito-unscoped-operators", [])]),
        new("grp-a-ticket-intake", "Ticket Intake (A)", A, [TikitoCreateOnlyA, .. ActiveStaffOf(A).Skip(29).Take(2)],
            [(RoleId(A, "ticket-intake"), "assignment-a-ticket-intake", [BrandRow(BrandA4), BrandRow(BrandA5)])]),
        // The critical same-assignment case: read over brand-a-1 through one assignment, delete over brand-a-2 through another.
        new("grp-a-brand-1-reviewers", "Brand 1 Reviewers (A)", A, [TikitoDeleteOnlyA, ScenarioD],
            [(RoleId(A, "ticket-reviewer"), "assignment-a-brand-1-reviewers", [BrandRow("brand-a-1")])]),
        new("grp-a-brand-2-deleters", "Brand 2 Deletion (A)", A, [TikitoDeleteOnlyA],
            [(RoleId(A, "ticket-deletion"), "assignment-a-brand-2-deleters", [BrandRow("brand-a-2")])]),
        new("grp-a-brand-2-closers", "Brand 2 Closure (A)", A, [ScenarioD],
            [(RoleId(A, "ticket-closer"), "assignment-a-brand-2-closers", [BrandRow("brand-a-2")])]),
        new("grp-a-scenario-a-operators", "Brand 1 and 2 Operators (A)", A, [ScenarioA],
            [("role-a-tikito-operator", "assignment-a-scenario-a-operators", [BrandRow("brand-a-1"), BrandRow("brand-a-2")])]),
        new("grp-a-lotto-supervisors", "Lotto Supervisors (A)", A, [.. ActiveStaffOf(A).Skip(31).Take(2)],
            // brand-a-7 is withdrawn from Tikito (available in HR only): configured, unavailable here.
            [(RoleId(A, "ticket-supervisor"), "assignment-a-lotto-supervisors", [BrandRow(BrandA7), BrandRow(BrandA5)])]),

        // ---- org-b ----
        new("grp-b-tikito-operators", "Tikito Operators (B)", B, [TikitoOperatorB],
            [("role-b-tikito-operator", "assignment-b-tikito-operators", [BrandRow("brand-b-1"), BrandRow(BrandB2)])]),
        new("grp-b-tikito-viewers", "Tikito Viewers (B)", B, [TikitoViewerB, .. ActiveStaffOf(B).Skip(12).Take(4)],
            [("role-b-tikito-viewer", "assignment-b-tikito-viewers", [AllBrands])]),
        new("grp-b-ticket-reviewers", "Ticket Reviewers (B)", B, [.. ActiveStaffOf(B).Skip(16).Take(2)],
            [(RoleId(B, "ticket-reviewer"), "assignment-b-ticket-reviewers", [BrandRow(BrandB3), BrandRow(BrandB4)])]),

        // ---- org-az ----
        new("grp-az-tikito-administrators", "Tikito Administrators (AZ)", AZ, [TikitoAdministratorAzerbaijan],
            [(RoleId(AZ, "administrator"), "assignment-az-tikito-administrators", [AllBrands])]),
        new("grp-az-brand-operators", "Brand Operators (AZ)", AZ, [TikitoOperatorAzerbaijan, .. ActiveStaffOf(AZ).Take(4)],
            [(RoleId(AZ, "brand-operator"), "assignment-az-brand-operators", [AllBrands])]),
        new("grp-az-assignment-managers", "Ticket Assignment Managers (AZ)", AZ, [TikitoAssignmentManagerAzerbaijan],
            [(RoleId(AZ, "ticket-assignment-manager"), "assignment-az-assignment-managers", [BrandRow(BrandAz1), BrandRow(BrandAz2)])]),
        new("grp-az-closure-operators", "Ticket Closure Operators (AZ)", AZ, [TikitoClosureOperatorAzerbaijan],
            [(RoleId(AZ, "ticket-closure-operator"), "assignment-az-closure-operators", [BrandRow(BrandAz3)])]),
        new("grp-az-tikito-viewers", "Tikito Viewers (AZ)", AZ, [.. ActiveStaffOf(AZ).Skip(4).Take(8)],
            [(RoleId(AZ, "viewer"), "assignment-az-tikito-viewers", [BrandRow(BrandAz1), BrandRow(BrandAz2), BrandRow(BrandAz3), BrandRow(BrandAz4), BrandRow(BrandAz8)]),
             (RoleId(AZ, "ticket-reviewer"), "assignment-az-tikito-viewers-review", [BrandRow(BrandAz1)])]),

        // ---- org-tr ----
        new("grp-tr-brand-operators", "Brand Operators (TR)", TR, [TikitoOperatorTurkey, .. ActiveStaffOf(TR).Skip(16).Take(3)],
            [(RoleId(TR, "brand-operator"), "assignment-tr-brand-operators", [BrandRow(BrandTr1), BrandRow(BrandTr2)])]),
        new("grp-tr-ticket-reviewers", "Ticket Reviewers (TR)", TR, [TikitoReviewerTurkey],
            [(RoleId(TR, "ticket-reviewer"), "assignment-tr-ticket-reviewers", [BrandRow(BrandTr3)])]),
        new("grp-tr-ticket-supervisors", "Ticket Supervisors (TR)", TR, [TikitoSupervisorTurkey],
            [(RoleId(TR, "ticket-supervisor"), "assignment-tr-ticket-supervisors", [AllBrands])]),
        new("grp-tr-tikito-viewers", "Tikito Viewers (TR)", TR, [.. ActiveStaffOf(TR).Skip(19).Take(6)],
            [(RoleId(TR, "viewer"), "assignment-tr-tikito-viewers", [AllBrands]),
             (RoleId(TR, "ticket-reviewer"), "assignment-tr-tikito-viewers-review", [BrandRow(BrandTr1), BrandRow(BrandTr2), BrandRow(BrandTr3)])]),

        // ---- org-c (disabled organization; retained) ----
        new("grp-c-tikito-operators", "Tikito Operators (C)", C, [TikitoOperatorArchive],
            [(RoleId(C, "operator"), "assignment-c-tikito-operators", [BrandRow(BrandC1)])])
    ];

    public static IReadOnlyList<Group> Groups => [.. Grants.Select(grant => new Group(grant.GroupId, grant.GroupName, ProductId, grant.OrganizationId))];

    public static IReadOnlyList<GroupMembership> GroupMemberships =>
        [.. Grants.SelectMany(grant => grant.Members.Select(user => new GroupMembership(MembershipId(user, grant.OrganizationId), grant.GroupId)))];

    public static IReadOnlyList<Assignment> Assignments =>
        [.. Grants.SelectMany(grant => grant.Assignments.Select(a => new Assignment(a.AssignmentId, grant.OrganizationId, grant.GroupId, a.RoleId)))];

    public static IReadOnlyList<AssignmentScope> AssignmentScopes =>
        [.. Grants.SelectMany(grant => grant.Assignments.SelectMany(a => a.Scopes.Select((scope, index) =>
            new AssignmentScope($"scope-{a.AssignmentId["assignment-".Length..]}-{index + 1}", a.AssignmentId, scope.Kind, scope.Value))))];

    public static AccessConfigurationTables Tables => new()
    {
        OrganizationProducts = OrganizationProducts,
        OrganizationProductBrands = OrganizationProductBrands,
        Roles = Roles,
        RolePermissions = RolePermissions,
        Groups = Groups,
        GroupMemberships = GroupMemberships,
        Assignments = Assignments,
        AssignmentScopes = AssignmentScopes
    };
}
