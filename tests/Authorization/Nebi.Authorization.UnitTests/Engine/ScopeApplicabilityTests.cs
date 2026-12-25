using Nebi.Authorization.Features.Decide;

namespace Nebi.Authorization.UnitTests.Engine;

/// <summary>
/// What counts as a reach when no target is being resolved.
/// </summary>
/// <remarks>
/// <para>
/// The administrative summary has to decide whether a scope-bearing permission is usable without
/// enumerating every employee and brand in the organization. It does that by asking whether a
/// reach is configured at all — which is this.
/// </para>
/// <para>
/// A row naming something that no longer exists is the dangerous case: counting it would report
/// unrestricted access on the strength of a dangling reference. The configuration validator
/// refuses to publish such a row, so the state is unreachable through the API and through the
/// store, and these tests reach the evaluator directly to prove the defence is real rather than
/// assumed.
/// </para>
/// </remarks>
public class ScopeApplicabilityTests
{
    [Fact]
    public void A_row_of_the_requested_dimension_is_a_reach()
    {
        var snapshot = new StubSnapshot { DirectoryGroups = { "dg-a-finance" } };

        Assert.True(ScopeEvaluator.HasApplicableScope(
            snapshot,
            Assignment(new AuthorizationScopeRow("s1", ScopeKind.DirectoryGroup, "dg-a-finance")),
            ScopeDimension.Person));
    }

    [Fact]
    public void A_row_of_another_dimension_is_not_a_reach()
    {
        var snapshot = new StubSnapshot { Brands = { "brand-a-1" } };

        // A Brand row says nothing about which people are in reach.
        Assert.False(ScopeEvaluator.HasApplicableScope(
            snapshot,
            Assignment(new AuthorizationScopeRow("s1", ScopeKind.Brand, "brand-a-1")),
            ScopeDimension.Person));
    }

    [Fact]
    public void An_assignment_with_no_rows_is_not_a_reach()
        => Assert.False(ScopeEvaluator.HasApplicableScope(
            new StubSnapshot(), Assignment(), ScopeDimension.Person));

    [Fact]
    public void A_directory_group_row_naming_nothing_is_not_a_reach()
    {
        // The row is of the right dimension and points at a group that does not exist. Treating
        // it as a reach would report the permission as usable when the engine will refuse every
        // target.
        var snapshot = new StubSnapshot();

        Assert.False(ScopeEvaluator.HasApplicableScope(
            snapshot,
            Assignment(new AuthorizationScopeRow("s1", ScopeKind.DirectoryGroup, "dg-nowhere")),
            ScopeDimension.Person));
    }

    [Fact]
    public void A_person_row_naming_nobody_is_not_a_reach()
        => Assert.False(ScopeEvaluator.HasApplicableScope(
            new StubSnapshot(),
            Assignment(new AuthorizationScopeRow("s1", ScopeKind.Person, "emp-nobody")),
            ScopeDimension.Person));

    [Fact]
    public void A_brand_row_naming_nothing_is_not_a_reach()
        => Assert.False(ScopeEvaluator.HasApplicableScope(
            new StubSnapshot(),
            Assignment(new AuthorizationScopeRow("s1", ScopeKind.Brand, "brand-nowhere")),
            ScopeDimension.Brand));

    [Fact]
    public void A_value_bearing_row_with_no_value_is_not_a_reach()
        => Assert.False(ScopeEvaluator.HasApplicableScope(
            new StubSnapshot(),
            Assignment(new AuthorizationScopeRow("s1", ScopeKind.DirectoryGroup, null)),
            ScopeDimension.Person));

    [Theory]
    [InlineData(ScopeKind.Self, ScopeDimension.Person)]
    [InlineData(ScopeKind.EveryoneInOrganization, ScopeDimension.Person)]
    [InlineData(ScopeKind.AllBrandsOfOrganization, ScopeDimension.Brand)]
    public void A_row_that_takes_no_value_has_nothing_to_dangle(ScopeKind kind, ScopeDimension dimension)
    {
        // These take their meaning from the asker and the assignment, so there is no reference to
        // break. A caller with no employee record reaches nobody through Self, but that is a
        // property of the caller and the decision reports it per target.
        Assert.True(ScopeEvaluator.HasApplicableScope(
            new StubSnapshot(), Assignment(new AuthorizationScopeRow("s1", kind, null)), dimension));
    }

    [Fact]
    public void One_resolvable_row_among_broken_ones_is_still_a_reach()
    {
        var snapshot = new StubSnapshot { DirectoryGroups = { "dg-a-finance" } };

        Assert.True(ScopeEvaluator.HasApplicableScope(
            snapshot,
            Assignment(
                new AuthorizationScopeRow("s1", ScopeKind.DirectoryGroup, "dg-nowhere"),
                new AuthorizationScopeRow("s2", ScopeKind.DirectoryGroup, "dg-a-finance")),
            ScopeDimension.Person));
    }

    private static AuthorizationAssignment Assignment(params AuthorizationScopeRow[] scopes) => new(
        "assignment-1", "grp-1", "Group", "role-1", "Role", "org-a", "hr",
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "hr.employee.update" },
        scopes);

    /// <summary>
    /// A snapshot that knows only which references resolve.
    /// </summary>
    /// <remarks>
    /// A stub is right here and nowhere else in these tests: the question under test is what the
    /// evaluator does with a configuration the real store refuses to hold.
    /// </remarks>
    private sealed class StubSnapshot : IAccessConfigurationSnapshot
    {
        public HashSet<string> DirectoryGroups { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> Employees { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> Brands { get; } = new(StringComparer.OrdinalIgnoreCase);

        public bool DirectoryGroupExists(string directoryGroupId) => DirectoryGroups.Contains(directoryGroupId);

        public AuthorizationEmployee? FindEmployee(string employeeId)
            => Employees.Contains(employeeId) ? new AuthorizationEmployee(employeeId, "org-a", null) : null;

        public AuthorizationBrand? FindBrand(string brandId)
            => Brands.Contains(brandId) ? new AuthorizationBrand(brandId, "org-a") : null;

        public AuthorizationUser? FindUser(string userId) => null;

        public AuthorizationOrganization? FindOrganization(string organizationId) => null;

        public AuthorizationMembership? FindMembership(string userId, string organizationId) => null;

        public bool IsActiveMember(string userId, string organizationId) => false;

        public AuthorizationProduct? FindProduct(string productId) => null;

        public AuthorizationPermission? FindPermission(string permissionKey) => null;

        public IReadOnlyList<AuthorizationAssignment> GetAssignments(
            string userId, string organizationId, string productId) => [];

        public bool IsDirectoryGroupMember(string directoryGroupId, string employeeId) => false;

        public bool IsProductEnabledForOrganization(string organizationId, string productId) => false;

        public bool IsProductSubscribed(string organizationId, string productId) => false;

        public bool IsBrandAvailable(string organizationId, string productId, string brandId) => Brands.Contains(brandId);

        public IReadOnlyList<string> GetAvailableBrandIds(string organizationId, string productId) => [.. Brands.Order(StringComparer.Ordinal)];

        public IReadOnlyList<AuthorizationEmployee> FindEmployeesOfUser(string userId, string organizationId) => [];
    }
}
