using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.UnitTests.Builders;
using static Nebi.Authorization.UnitTests.Builders.Scenarios;
using AmEntities = Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.Authorization.UnitTests.Engine;

/// <summary>
/// The branches the engine keeps for configuration the store refuses to hold.
/// </summary>
/// <remarks>
/// <para>
/// The validator refuses a scope row with no value, a row naming something that does not exist,
/// and a status or kind outside the enum. The engine still has to answer if such a row ever
/// reaches it — through a future store, a migration, or a bug — and the only acceptable answer
/// is a refusal, never an allow and never a guess. These tests reach the evaluator with a stub
/// snapshot, which is the one place a stub is right: the question is what the engine does with
/// data the real store cannot produce.
/// </para>
/// </remarks>
public class DefensiveBranchTests
{
    private static readonly AuthorizationPermission PersonPermission = new(EmployeeUpdate, Hr, ScopeDimension.Person, EntityStatus.Active);
    private static readonly AuthorizationPermission BrandPermission = new(BrandReportRead, Hr, ScopeDimension.Brand, EntityStatus.Active);

    private static AuthorizationAssignment Carrying(string key, params AuthorizationScopeRow[] rows)
        => new("asg", "grp", "Group", "role", "Role", OrgA, Hr, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { key }, rows);

    private static AuthorizationDecisionInput Input(string key, string? targetType, string? targetId, string user = Manager)
        => Decisions.Ask(user, OrgA, Hr, key, targetType, targetId);

    // ---- rows the validator would refuse -------------------------------------------------------------

    [Theory]
    [InlineData(ScopeKind.Person)]
    [InlineData(ScopeKind.DirectoryGroup)]
    public void A_person_dimension_row_with_no_value_reaches_nobody(ScopeKind kind)
    {
        var snapshot = new StubSnapshot { Employees = { (Finance1, OrgA, null) } };

        var result = ScopeEvaluator.Evaluate(
            snapshot,
            Input(EmployeeUpdate, "Person", Finance1),
            PersonPermission,
            [Carrying(EmployeeUpdate, new AuthorizationScopeRow("s1", kind, null), new AuthorizationScopeRow("s2", kind, ""))]);

        Assert.False(result.Allowed);
        // The rows are of the right dimension, so a reach was considered and simply did not match.
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    [Fact]
    public void A_brand_row_with_no_value_reaches_nothing()
    {
        var snapshot = new StubSnapshot { Brands = { (BrandA1, OrgA) } };

        var result = ScopeEvaluator.Evaluate(
            snapshot,
            Input(BrandReportRead, "Brand", BrandA1),
            BrandPermission,
            [Carrying(BrandReportRead, new AuthorizationScopeRow("s1", ScopeKind.Brand, null))]);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    [Fact]
    public void A_directory_group_row_naming_a_group_the_directory_does_not_publish_reaches_nobody()
    {
        var snapshot = new StubSnapshot { Employees = { (Finance1, OrgA, null) } };

        var result = ScopeEvaluator.Evaluate(
            snapshot,
            Input(EmployeeUpdate, "Person", Finance1),
            PersonPermission,
            [Carrying(EmployeeUpdate, new AuthorizationScopeRow("s1", ScopeKind.DirectoryGroup, "dg-nowhere"))]);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    [Fact]
    public void A_directory_group_row_naming_another_organizations_group_reaches_nobody_even_if_the_directory_lists_the_target()
    {
        var snapshot = new StubSnapshot
        {
            Employees = { (Finance1, OrgA, null) },
            DirectoryGroups = { DgFinanceB },
            DirectoryGroupOrganizations = { [DgFinanceB] = OrgB },
            DirectoryMembers = { (DgFinanceB, Finance1) }
        };
        var carrying = Carrying(EmployeeUpdate, new AuthorizationScopeRow("s1", ScopeKind.DirectoryGroup, DgFinanceB));

        var result = ScopeEvaluator.Evaluate(snapshot, Input(EmployeeUpdate, "Person", Finance1), PersonPermission, [carrying]);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
        Assert.False(ScopeEvaluator.HasApplicableScope(snapshot, carrying, ScopeDimension.Person));
    }

    [Fact]
    public void A_person_row_and_a_brand_row_with_no_value_are_not_reaches_in_the_summary_either()
    {
        var snapshot = new StubSnapshot();

        Assert.False(ScopeEvaluator.HasApplicableScope(snapshot, Carrying(EmployeeUpdate, new AuthorizationScopeRow("s1", ScopeKind.Person, null)), ScopeDimension.Person));
        Assert.False(ScopeEvaluator.HasApplicableScope(snapshot, Carrying(EmployeeUpdate, new AuthorizationScopeRow("s1", ScopeKind.Person, "")), ScopeDimension.Person));
        Assert.False(ScopeEvaluator.HasApplicableScope(snapshot, Carrying(BrandReportRead, new AuthorizationScopeRow("s1", ScopeKind.Brand, null)), ScopeDimension.Brand));
        Assert.False(ScopeEvaluator.HasApplicableScope(snapshot, Carrying(BrandReportRead, new AuthorizationScopeRow("s1", ScopeKind.Brand, "")), ScopeDimension.Brand));
    }

    [Fact]
    public void A_self_row_against_a_record_with_no_linked_user_reaches_nobody()
    {
        var snapshot = new StubSnapshot { Employees = { (Finance1, OrgA, null) } };

        var result = ScopeEvaluator.Evaluate(
            snapshot,
            Input(EmployeeUpdate, "Person", Finance1, user: Finance1),
            PersonPermission,
            [Carrying(EmployeeUpdate, new AuthorizationScopeRow("s1", ScopeKind.Self, null))]);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, result.Reason);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_target_type_is_treated_as_absent(string targetType)
    {
        var snapshot = new StubSnapshot { Employees = { (Finance1, OrgA, null) } };

        var result = ScopeEvaluator.Evaluate(
            snapshot,
            Input(EmployeeUpdate, targetType, Finance1),
            PersonPermission,
            [Carrying(EmployeeUpdate, new AuthorizationScopeRow("s1", ScopeKind.Person, Finance1))]);

        Assert.True(result.Allowed);
    }

    // ---- values outside the enums -------------------------------------------------------------------------

    [Fact]
    public void A_scope_kind_outside_the_enum_has_no_dimension_and_is_refused_loudly()
    {
        // A kind nobody mapped must not silently become "no reach" or "every reach".
        Assert.Throws<ArgumentOutOfRangeException>(() => ScopeKinds.DimensionOf((ScopeKind)99));
        Assert.False(ScopeKinds.RequiresValue((ScopeKind)99));
    }

    [Theory]
    [InlineData(ScopeKind.Person, true)]
    [InlineData(ScopeKind.DirectoryGroup, true)]
    [InlineData(ScopeKind.Brand, true)]
    [InlineData(ScopeKind.Self, false)]
    [InlineData(ScopeKind.EveryoneInOrganization, false)]
    [InlineData(ScopeKind.AllBrandsOfOrganization, false)]
    public void Exactly_the_kinds_that_name_one_entity_require_a_value(ScopeKind kind, bool requiresValue)
        => Assert.Equal(requiresValue, ScopeKinds.RequiresValue(kind));

    [Theory]
    [InlineData(ScopeKind.Person, ScopeDimension.Person)]
    [InlineData(ScopeKind.DirectoryGroup, ScopeDimension.Person)]
    [InlineData(ScopeKind.EveryoneInOrganization, ScopeDimension.Person)]
    [InlineData(ScopeKind.Self, ScopeDimension.Person)]
    [InlineData(ScopeKind.Brand, ScopeDimension.Brand)]
    [InlineData(ScopeKind.AllBrandsOfOrganization, ScopeDimension.Brand)]
    public void Every_kind_maps_to_exactly_one_dimension_and_none_to_None(ScopeKind kind, ScopeDimension dimension)
    {
        Assert.Equal(dimension, ScopeKinds.DimensionOf(kind));
        Assert.NotEqual(ScopeDimension.None, ScopeKinds.DimensionOf(kind));
    }

    [Fact]
    public void A_user_status_outside_the_enum_is_refused_with_an_exception_not_decided()
    {
        // The read adapter maps case by case and throws on an unmapped value: a decision over
        // corrupt data fails closed, loudly, instead of guessing active or disabled.
        var tables = Standard().Build();
        var engine = TestEngine.Create(tables with
        {
            Users = [.. tables.Users.Select(user => user.UserId == Alice ? user with { Status = (AmEntities.EntityStatus)99 } : user)]
        });

        Assert.Throws<ArgumentOutOfRangeException>(() => engine.Decide(Alice, OrgA, Crm, CrmRead));
    }

    [Fact]
    public void A_permission_dimension_outside_the_enum_is_refused_with_an_exception_not_decided()
    {
        var tables = Standard().Build();
        var engine = TestEngine.Create(tables with
        {
            Permissions = [.. tables.Permissions.Select(permission => permission.PermissionKey == CrmRead ? permission with { TargetDimension = (AmEntities.ScopeDimension)99 } : permission)]
        });

        Assert.Throws<ArgumentOutOfRangeException>(() => engine.Decide(Alice, OrgA, Crm, CrmRead));
    }

    [Fact]
    public void A_scope_kind_outside_the_enum_in_the_configuration_is_refused_with_an_exception_not_decided()
    {
        // A valueless unknown kind passes the validator (it requires no value and nothing is
        // resolved); the adapter refuses to map it rather than letting it be read as a reach.
        var tables = HrScenario().Assign("asg", "grp-a-managers", "role-a-updater").Build();
        var engine = TestEngine.Create(tables with
        {
            AssignmentScopes = [new AmEntities.AssignmentScope("scope-x", "asg", (AmEntities.ScopeKind)99, null)]
        });

        Assert.Throws<ArgumentOutOfRangeException>(() => engine.Person(Manager, OrgA, Hr, EmployeeUpdate, Finance1));
    }

    [Fact]
    public void Matches_treats_a_missing_side_as_no_match()
    {
        Assert.False(ScopeEvaluator.Matches(null, "x"));
        Assert.False(ScopeEvaluator.Matches("x", null));
        Assert.False(ScopeEvaluator.Matches(null, null));
        Assert.True(ScopeEvaluator.Matches("X", "x"));
        Assert.False(ScopeEvaluator.Matches("x", "y"));
    }

    [Fact]
    public void The_read_model_records_carry_what_the_adapter_mapped()
    {
        // The records are the contract between the adapter and the engine; every field the
        // adapter fills must be readable back, including the ones the engine does not consult.
        var assignment = Carrying(EmployeeUpdate);
        var permission = PersonPermission;

        Assert.Equal("asg", assignment.AssignmentId);
        Assert.Equal("grp", assignment.GroupId);
        Assert.Equal("Group", assignment.GroupName);
        Assert.Equal("role", assignment.RoleId);
        Assert.Equal("Role", assignment.RoleName);
        Assert.Equal(OrgA, assignment.OrganizationId);
        Assert.Equal(Hr, assignment.ProductId);
        Assert.Equal(EmployeeUpdate, permission.PermissionKey);
        Assert.Equal(Hr, permission.ProductId);
        Assert.Equal(ScopeDimension.Person, permission.TargetDimension);
        Assert.Equal(EntityStatus.Active, permission.Status);
    }

    /// <summary>A snapshot that knows only employees, brands and directory groups.</summary>
    private sealed class StubSnapshot : IAccessConfigurationSnapshot
    {
        public List<(string Id, string OrganizationId, string? UserId)> Employees { get; } = [];

        public List<(string Id, string OrganizationId)> Brands { get; } = [];

        public HashSet<string> DirectoryGroups { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<(string Group, string Employee)> DirectoryMembers { get; } = [];

        public AuthorizationEmployee? FindEmployee(string employeeId)
            => Employees.Where(employee => employee.Id == employeeId).Select(employee => new AuthorizationEmployee(employee.Id, employee.OrganizationId, employee.UserId)).FirstOrDefault();

        public AuthorizationBrand? FindBrand(string brandId)
            => Brands.Where(brand => brand.Id == brandId).Select(brand => new AuthorizationBrand(brand.Id, brand.OrganizationId)).FirstOrDefault();

        public AuthorizationDirectoryGroup? FindDirectoryGroup(string directoryGroupId)
            => DirectoryGroups.Contains(directoryGroupId)
                ? new AuthorizationDirectoryGroup(directoryGroupId, DirectoryGroupOrganizations.TryGetValue(directoryGroupId, out var organizationId) ? organizationId : OrgA)
                : null;

        /// <summary>Groups owned by somebody other than org-a, for the cross-organization branches.</summary>
        public Dictionary<string, string> DirectoryGroupOrganizations { get; } = new(StringComparer.OrdinalIgnoreCase);

        public bool IsDirectoryGroupMember(string directoryGroupId, string employeeId) => DirectoryMembers.Contains((directoryGroupId, employeeId));

        public AuthorizationUser? FindUser(string userId) => null;

        public AuthorizationOrganization? FindOrganization(string organizationId) => null;

        public AuthorizationMembership? FindMembership(string userId, string organizationId) => null;

        public bool IsActiveMember(string userId, string organizationId) => false;

        public AuthorizationProduct? FindProduct(string productId) => null;

        public AuthorizationPermission? FindPermission(string permissionKey) => null;

        public IReadOnlyList<AuthorizationAssignment> GetAssignments(string userId, string organizationId, string productId) => [];

        public bool IsProductEnabledForOrganization(string organizationId, string productId) => false;

        public bool IsProductSubscribed(string organizationId, string productId) => false;

        public bool IsBrandAvailable(string organizationId, string productId, string brandId)
            => Brands.Any(brand => brand.Id == brandId && brand.OrganizationId == organizationId);

        public IReadOnlyList<string> GetAvailableBrandIds(string organizationId, string productId)
            => [.. Brands.Where(brand => brand.OrganizationId == organizationId).Select(brand => brand.Id).Order(StringComparer.Ordinal)];

        public IReadOnlyList<AuthorizationEmployee> FindEmployeesOfUser(string userId, string organizationId)
            => [.. Employees.Where(employee => employee.UserId == userId && employee.OrganizationId == organizationId).Select(employee => new AuthorizationEmployee(employee.Id, employee.OrganizationId, employee.UserId))];
    }
}
