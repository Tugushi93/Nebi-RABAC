using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.Features.GetEffectivePermissions;
using Nebi.Authorization.Features.ResolveScope;
using Nebi.Authorization.UnitTests.Builders;
using static Nebi.Authorization.UnitTests.Builders.Scenarios;

namespace Nebi.Authorization.UnitTests.Engine;

/// <summary>
/// Defence in depth against configuration the store refuses to hold (requirement 16): a
/// directory group owned by another organization, a Person row naming somebody elsewhere, rows
/// with no value, a retired catalog entry still carried by a role.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Nebi.AccessManagement.MockData.Domain.Services.AccessConfigurationValidator"/>
/// rejects every one of these on seed and on every commit, so none can reach the engine through
/// the in-memory store. These tests drive the three handlers through a snapshot that lies, which
/// is what a future store, a migration or a bug would look like. The only acceptable answers are
/// a refusal and an empty listing — never an allow, never a reach, never a guess.
/// </para>
/// </remarks>
public class MalformedSnapshotTests
{
    private const string Asg = "asg-malformed";

    private static AuthorizationAssignment Carrying(string key, string organizationId, params AuthorizationScopeRow[] rows)
        => new(Asg, "grp", "Group", "role", "Role", organizationId, Hr, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { key }, rows);

    private static AuthorizationDecisionInput Decision(string key, string? targetType, string? targetId)
        => Decisions.Ask(Manager, OrgA, Hr, key, targetType, targetId);

    private static ScopeResolutionInput Collection(string key)
        => new() { UserId = Manager, OrganizationId = OrgA, ProductId = Hr, PermissionKey = key };

    private static EffectivePermissionsInput Summary()
        => new() { UserId = Manager, OrganizationId = OrgA, ProductId = Hr };

    /// <summary>A snapshot whose context gates all hold, so the row under test is what decides.</summary>
    private static LyingSnapshot Healthy() => new()
    {
        Employees = { (Finance1, OrgA, null), (FinanceB, OrgB, null) },
        DirectoryGroups = { (DgFinance, OrgA), (DgFinanceB, OrgB) },
        DirectoryMembers = { (DgFinance, Finance1), (DgFinanceB, FinanceB) },
        Brands = { (BrandA1, OrgA) }
    };

    // ---- a directory group of another organization ----------------------------------------------------

    [Fact]
    public void A_directory_group_of_another_organization_reaches_nobody_even_when_the_directory_lists_the_target_in_it()
    {
        // The lie: org-b's Finance group is said to contain org-a's Finance 1.
        var snapshot = Healthy();
        snapshot.DirectoryMembers.Add((DgFinanceB, Finance1));
        snapshot.Assignments.Add(Carrying(EmployeeUpdate, OrgA, new AuthorizationScopeRow("s1", ScopeKind.DirectoryGroup, DgFinanceB)));

        var decision = new DecideHandler(snapshot).Handle(Decision(EmployeeUpdate, "Person", Finance1));
        Assert.False(decision.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, decision.Reason);
        Assert.Equal([Asg], decision.Via);

        // The listing does not name the foreign group, and the summary does not count it as a reach.
        var listing = new ResolveScopeHandler(snapshot).Handle(Collection(EmployeeUpdate));
        Assert.True(listing.Allowed);
        Assert.Empty(listing.Scope!.DirectoryGroupIds);
        Assert.Equal(ResolvedScopeKinds.Restricted, listing.Scope.Kind);

        var summary = new GetEffectivePermissionsHandler(snapshot).Handle(Summary());
        Assert.Empty(summary.EffectivePermissions);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, Assert.Single(summary.IneffectivePermissions).Reason);
    }

    [Fact]
    public void The_same_group_identifier_owned_by_this_organization_is_a_reach_so_the_refusal_is_about_ownership_not_about_the_name()
    {
        var snapshot = Healthy();
        snapshot.Assignments.Add(Carrying(EmployeeUpdate, OrgA, new AuthorizationScopeRow("s1", ScopeKind.DirectoryGroup, DgFinance)));

        Assert.True(new DecideHandler(snapshot).Handle(Decision(EmployeeUpdate, "Person", Finance1)).Allowed);
        Assert.Equal([DgFinance], new ResolveScopeHandler(snapshot).Handle(Collection(EmployeeUpdate)).Scope!.DirectoryGroupIds);
        Assert.Equal([EmployeeUpdate], new GetEffectivePermissionsHandler(snapshot).Handle(Summary()).EffectivePermissions);
    }

    // ---- a Person row naming somebody elsewhere --------------------------------------------------------

    [Fact]
    public void A_person_row_naming_an_employee_of_another_organization_is_listed_as_nobody_and_counts_as_no_reach()
    {
        var snapshot = Healthy();
        snapshot.Assignments.Add(Carrying(EmployeeRead, OrgA, new AuthorizationScopeRow("s1", ScopeKind.Person, FinanceB)));

        // The decision refuses the foreign target before the row is consulted; the row itself is
        // what the listing and the summary are asked about.
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, new DecideHandler(snapshot).Handle(Decision(EmployeeRead, "Person", FinanceB)).Reason);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, new DecideHandler(snapshot).Handle(Decision(EmployeeRead, "Person", Finance1)).Reason);

        var listing = new ResolveScopeHandler(snapshot).Handle(Collection(EmployeeRead));
        Assert.True(listing.Allowed);
        Assert.Empty(listing.Scope!.PersonIds);

        var summary = new GetEffectivePermissionsHandler(snapshot).Handle(Summary());
        Assert.Empty(summary.EffectivePermissions);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, Assert.Single(summary.IneffectivePermissions).Reason);
    }

    // ---- rows with no value, in the collection resolution ---------------------------------------------

    [Theory]
    [InlineData(ScopeKind.Person, null)]
    [InlineData(ScopeKind.Person, "")]
    [InlineData(ScopeKind.DirectoryGroup, null)]
    [InlineData(ScopeKind.DirectoryGroup, "")]
    [InlineData(ScopeKind.DirectoryGroup, "dg-nowhere")]
    public void A_person_dimension_row_with_no_value_or_pointing_at_nothing_contributes_nothing_to_the_listing(ScopeKind kind, string? value)
    {
        var snapshot = Healthy();
        snapshot.Assignments.Add(Carrying(EmployeeList, OrgA, new AuthorizationScopeRow("s1", kind, value)));

        var listing = new ResolveScopeHandler(snapshot).Handle(Collection(EmployeeList));

        // The assignment contributed a row of the dimension, so it is named; the row names nothing.
        Assert.True(listing.Allowed);
        Assert.Equal(ResolvedScopeKinds.Restricted, listing.Scope!.Kind);
        Assert.Empty(listing.Scope.PersonIds);
        Assert.Empty(listing.Scope.DirectoryGroupIds);
        Assert.Equal([Asg], listing.Via);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void A_brand_row_with_no_value_contributes_nothing_to_the_listing(string? value)
    {
        var snapshot = Healthy();
        snapshot.Assignments.Add(Carrying(BrandReportRead, OrgA, new AuthorizationScopeRow("s1", ScopeKind.Brand, value)));

        var listing = new ResolveScopeHandler(snapshot).Handle(Collection(BrandReportRead));

        Assert.True(listing.Allowed);
        Assert.Empty(listing.Scope!.BrandIds);
        Assert.False(listing.Scope.AllBrandsOfOrganization);
    }

    // ---- a retired catalog entry a role still carries -------------------------------------------------

    [Fact]
    public void A_key_whose_catalog_entry_is_retired_is_unknown_to_the_decision_the_listing_and_the_summary()
    {
        var snapshot = Healthy();
        snapshot.Permissions[ProfileRead] = new AuthorizationPermission(ProfileRead, Hr, ScopeDimension.None, EntityStatus.Disabled);
        snapshot.Assignments.Add(Carrying(ProfileRead, OrgA));

        Assert.Equal(DecisionReasonCodes.UnknownPermission, new DecideHandler(snapshot).Handle(Decision(ProfileRead, null, null)).Reason);
        Assert.Equal(DecisionReasonCodes.UnknownPermission, new ResolveScopeHandler(snapshot).Handle(Collection(ProfileRead)).Reason);

        var summary = new GetEffectivePermissionsHandler(snapshot).Handle(Summary());
        Assert.Equal([ProfileRead], summary.ConfiguredPermissions);
        Assert.Empty(summary.EffectivePermissions);
        Assert.Equal(DecisionReasonCodes.UnknownPermission, Assert.Single(summary.IneffectivePermissions).Reason);
    }

    // ---- the evaluator asked a question the decide handler never asks ---------------------------------

    [Fact]
    public void The_evaluator_asked_to_resolve_a_target_for_a_dimensionless_permission_refuses_it_as_missing()
    {
        // DecideHandler never calls the evaluator for a None-dimension key; if anything else ever
        // does, there is no target to resolve and the answer is a refusal, not an allow.
        var permission = new AuthorizationPermission(ProfileRead, Hr, ScopeDimension.None, EntityStatus.Active);

        var result = ScopeEvaluator.Evaluate(Healthy(), Decision(ProfileRead, null, Finance1), permission, [Carrying(ProfileRead, OrgA)]);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetMissing, result.Reason);
    }

    /// <summary>
    /// A snapshot that says whatever a test puts in it. Context gates hold for the manager in
    /// org-a and HR unless a test says otherwise; the catalog knows the HR keys of the scenarios.
    /// </summary>
    private sealed class LyingSnapshot : IAccessConfigurationReadPort, IAccessConfigurationSnapshot
    {
        public List<(string Id, string OrganizationId, string? UserId)> Employees { get; } = [];

        public List<(string Id, string OrganizationId)> DirectoryGroups { get; } = [];

        public HashSet<(string Group, string Employee)> DirectoryMembers { get; } = [];

        public List<(string Id, string OrganizationId)> Brands { get; } = [];

        public List<AuthorizationAssignment> Assignments { get; } = [];

        public Dictionary<string, AuthorizationPermission> Permissions { get; } = new(StringComparer.OrdinalIgnoreCase)
        {
            [EmployeeUpdate] = new(EmployeeUpdate, Hr, ScopeDimension.Person, EntityStatus.Active),
            [EmployeeRead] = new(EmployeeRead, Hr, ScopeDimension.Person, EntityStatus.Active),
            [EmployeeList] = new(EmployeeList, Hr, ScopeDimension.Person, EntityStatus.Active),
            [ProfileRead] = new(ProfileRead, Hr, ScopeDimension.None, EntityStatus.Active),
            [BrandReportRead] = new(BrandReportRead, Hr, ScopeDimension.Brand, EntityStatus.Active)
        };

        public IAccessConfigurationSnapshot GetSnapshot() => this;

        public AuthorizationUser? FindUser(string userId) => new(userId, EntityStatus.Active);

        public AuthorizationOrganization? FindOrganization(string organizationId) => new(organizationId, EntityStatus.Active);

        public bool IsActiveMember(string userId, string organizationId) => true;

        public AuthorizationMembership? FindMembership(string userId, string organizationId) => new($"mem-{userId}-{organizationId}", EntityStatus.Active);

        public AuthorizationProduct? FindProduct(string productId) => new(productId, EntityStatus.Active);

        public AuthorizationPermission? FindPermission(string permissionKey) => Permissions.GetValueOrDefault(permissionKey);

        public IReadOnlyList<AuthorizationAssignment> GetAssignments(string userId, string organizationId, string productId)
            => [.. Assignments.Where(assignment => assignment.OrganizationId == organizationId && assignment.ProductId == productId)];

        public AuthorizationEmployee? FindEmployee(string employeeId)
            => Employees.Where(employee => employee.Id == employeeId).Select(employee => new AuthorizationEmployee(employee.Id, employee.OrganizationId, employee.UserId)).FirstOrDefault();

        public bool IsDirectoryGroupMember(string directoryGroupId, string employeeId) => DirectoryMembers.Contains((directoryGroupId, employeeId));

        public AuthorizationDirectoryGroup? FindDirectoryGroup(string directoryGroupId)
            => DirectoryGroups.Where(group => group.Id == directoryGroupId).Select(group => new AuthorizationDirectoryGroup(group.Id, group.OrganizationId)).FirstOrDefault();

        public AuthorizationBrand? FindBrand(string brandId)
            => Brands.Where(brand => brand.Id == brandId).Select(brand => new AuthorizationBrand(brand.Id, brand.OrganizationId)).FirstOrDefault();

        public bool IsBrandAvailable(string organizationId, string productId, string brandId)
            => Brands.Any(brand => brand.Id == brandId && brand.OrganizationId == organizationId);

        public IReadOnlyList<string> GetAvailableBrandIds(string organizationId, string productId)
            => [.. Brands.Where(brand => brand.OrganizationId == organizationId).Select(brand => brand.Id).Order(StringComparer.Ordinal)];

        public IReadOnlyList<AuthorizationEmployee> FindEmployeesOfUser(string userId, string organizationId)
            => [.. Employees.Where(employee => employee.UserId == userId && employee.OrganizationId == organizationId).Select(employee => new AuthorizationEmployee(employee.Id, employee.OrganizationId, employee.UserId))];

        public bool IsProductEnabledForOrganization(string organizationId, string productId) => true;

        public bool IsProductSubscribed(string organizationId, string productId) => true;
    }
}
