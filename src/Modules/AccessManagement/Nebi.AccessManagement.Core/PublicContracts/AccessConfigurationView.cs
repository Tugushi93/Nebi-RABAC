using System.Collections.Frozen;
using Nebi.AccessManagement.Core.Domain.Entities;

namespace Nebi.AccessManagement.Core.PublicContracts;

/// <summary>
/// The public read contract of the AccessManagement module.
/// </summary>
/// <remarks>
/// This is the only way another module reads access configuration. It hands out one consistent
/// view and has no write surface at all, so a consumer cannot modify configuration through it.
/// </remarks>
public interface IAccessConfigurationReader
{
    /// <summary>
    /// The configuration as it stands right now.
    /// </summary>
    /// <remarks>
    /// The returned view never changes. A commit publishes a new one; readers holding the old
    /// view keep seeing the configuration they started with, which is what makes a single
    /// authorization decision internally consistent.
    /// </remarks>
    AccessConfigurationView GetCurrent();
}

/// <summary>
/// One immutable, indexed view of the whole access configuration.
/// </summary>
/// <remarks>
/// Built once per commit. Every lookup here is a dictionary hit against frozen collections; no
/// query recomputes a join at read time. Rebuilding the indexes on each commit is the trade this
/// phase makes: administrative changes are rare and decisions are not.
/// </remarks>
public sealed class AccessConfigurationView
{
    private readonly FrozenDictionary<string, User> _users;
    private readonly FrozenDictionary<string, Organization> _organizations;
    private readonly FrozenDictionary<string, OrganizationMembership> _memberships;
    private readonly FrozenDictionary<string, Product> _products;
    private readonly FrozenDictionary<string, Permission> _permissions;
    private readonly FrozenDictionary<string, Role> _roles;
    private readonly FrozenDictionary<string, Group> _groups;
    private readonly FrozenDictionary<string, GroupRole> _grants;
    private readonly FrozenDictionary<string, Employee> _employees;
    private readonly FrozenDictionary<string, Brand> _brands;
    private readonly FrozenDictionary<string, Department> _departments;
    private readonly FrozenDictionary<string, DirectoryGroup> _directoryGroups;
    private readonly FrozenSet<string> _directoryGroupMembers;
    private readonly FrozenDictionary<string, string[]> _directoryGroupsByEmployee;
    private readonly FrozenDictionary<string, Employee> _employeesByUser;

    private readonly FrozenDictionary<string, GrantView[]> _grantsByUser;
    private readonly FrozenDictionary<string, string[]> _membersByGroup;
    private readonly FrozenDictionary<string, string[]> _permissionsByRole;
    private readonly FrozenDictionary<string, ScopeAssignment[]> _scopesByGrant;

    public AccessConfigurationView(AccessConfigurationTables tables)
    {
        ArgumentNullException.ThrowIfNull(tables);

        Tables = tables;
        Revision = tables.Revision;

        _users = Index(tables.Users, user => user.UserId);
        _organizations = Index(tables.Organizations, organization => organization.OrganizationId);
        _products = Index(tables.Products, product => product.ProductId);
        _permissions = Index(tables.Permissions, permission => permission.PermissionKey);
        _roles = Index(tables.Roles, role => role.RoleId);
        _groups = Index(tables.Groups, group => group.GroupId);
        _grants = Index(tables.GroupRoles, grant => grant.GrantId);
        _employees = Index(tables.Employees, employee => employee.EmployeeId);
        _brands = Index(tables.Brands, brand => brand.BrandId);
        _departments = Index(tables.Departments, department => department.DepartmentId);
        _directoryGroups = Index(tables.DirectoryGroups, group => group.DirectoryGroupId);

        _directoryGroupMembers = tables.DirectoryGroupMembers
            .Select(member => DirectoryMemberKey(member.DirectoryGroupId, member.EmployeeId))
            .ToFrozenSet(StringComparer.OrdinalIgnoreCase);

        _directoryGroupsByEmployee = GroupBy(
            tables.DirectoryGroupMembers, member => member.EmployeeId, member => member.DirectoryGroupId);

        _employeesByUser = tables.Employees
            .Where(employee => !string.IsNullOrWhiteSpace(employee.UserId))
            .GroupBy(employee => employee.UserId!, StringComparer.OrdinalIgnoreCase)
            .ToFrozenDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        _memberships = tables.OrganizationMemberships.ToFrozenDictionary(
            membership => MembershipKey(membership.UserId, membership.OrganizationId),
            membership => membership,
            StringComparer.OrdinalIgnoreCase);

        _membersByGroup = GroupBy(tables.UserGroups, link => link.GroupId, link => link.UserId);
        _permissionsByRole = GroupBy(tables.RolePermissions, link => link.RoleId, link => link.PermissionKey);

        _scopesByGrant = tables.ScopeAssignments
            .GroupBy(scope => scope.GrantId, StringComparer.OrdinalIgnoreCase)
            .ToFrozenDictionary(group => group.Key, group => group.ToArray(), StringComparer.OrdinalIgnoreCase);

        _grantsByUser = BuildGrantsByUser(tables);

        AuditRecords = tables.AuditRecords;
        Organizations = tables.Organizations;
        Products = tables.Products;
        Users = tables.Users;
        Departments = tables.Departments;
        Employees = tables.Employees;
        Brands = tables.Brands;
    }

    /// <summary>
    /// The tables this view was built from. Exposed so a commit can start from exactly what
    /// readers are seeing, rather than from a separately tracked copy that could drift from it.
    /// </summary>
    public AccessConfigurationTables Tables { get; }

    /// <summary>Monotonic revision of the configuration this view was built from.</summary>
    public long Revision { get; }

    public IReadOnlyList<User> Users { get; }

    public IReadOnlyList<Organization> Organizations { get; }

    public IReadOnlyList<Product> Products { get; }

    public IReadOnlyList<Department> Departments { get; }

    public IReadOnlyList<Employee> Employees { get; }

    public IReadOnlyList<Brand> Brands { get; }

    public IReadOnlyList<AuditRecord> AuditRecords { get; }

    public User? FindUser(string? userId) => Get(_users, userId);

    public Organization? FindOrganization(string? organizationId) => Get(_organizations, organizationId);

    public Product? FindProduct(string? productId) => Get(_products, productId);

    public Permission? FindPermission(string? permissionKey) => Get(_permissions, permissionKey);

    public Role? FindRole(string? roleId) => Get(_roles, roleId);

    public Group? FindGroup(string? groupId) => Get(_groups, groupId);

    public GroupRole? FindGrant(string? grantId) => Get(_grants, grantId);

    public Employee? FindEmployee(string? employeeId) => Get(_employees, employeeId);

    public Brand? FindBrand(string? brandId) => Get(_brands, brandId);

    public Department? FindDepartment(string? departmentId) => Get(_departments, departmentId);

    public DirectoryGroup? FindDirectoryGroup(string? directoryGroupId) => Get(_directoryGroups, directoryGroupId);

    /// <summary>
    /// True when the directory publishes this employee as a member of this group.
    /// </summary>
    /// <remarks>
    /// One set lookup. This is the whole of what authorization asks about organizational
    /// structure: the directory has already decided who is in a unit, and whether "the unit" or
    /// "the unit and everything beneath it" was meant is settled by which group was named.
    /// </remarks>
    public bool IsDirectoryGroupMember(string? directoryGroupId, string? employeeId)
        => directoryGroupId is not null &&
           employeeId is not null &&
           _directoryGroupMembers.Contains(DirectoryMemberKey(directoryGroupId, employeeId));

    /// <summary>The Directory Groups one employee belongs to.</summary>
    public IReadOnlyList<string> GetDirectoryGroupsOfEmployee(string? employeeId)
        => employeeId is not null && _directoryGroupsByEmployee.TryGetValue(employeeId, out var groups)
            ? groups
            : [];

    /// <summary>
    /// The employee record linked to a platform user, if there is one.
    /// </summary>
    /// <remarks>
    /// Not every user has an employee record, and not every employee has a user. Self and
    /// HolderGroup scope both resolve through this link and reach nothing without it.
    /// </remarks>
    public Employee? FindEmployeeByUserId(string? userId)
        => userId is not null && _employeesByUser.TryGetValue(userId, out var employee) ? employee : null;

    /// <summary>True only for a membership row that exists and is active.</summary>
    public bool IsActiveMember(string? userId, string? organizationId)
        => userId is not null &&
           organizationId is not null &&
           _memberships.TryGetValue(MembershipKey(userId, organizationId), out var membership) &&
           membership.Status == EntityStatus.Active;

    public IReadOnlyList<string> GetGroupMembers(string groupId)
        => _membersByGroup.TryGetValue(groupId, out var members) ? members : [];

    public IReadOnlyList<string> GetRolePermissions(string roleId)
        => _permissionsByRole.TryGetValue(roleId, out var keys) ? keys : [];

    public IReadOnlyList<ScopeAssignment> GetGrantScopes(string grantId)
        => _scopesByGrant.TryGetValue(grantId, out var scopes) ? scopes : [];

    public IEnumerable<Group> GetGroups(string productId, string organizationId)
        => _groups.Values.Where(group =>
            Matches(group.ProductId, productId) && Matches(group.OrganizationId, organizationId));

    public IEnumerable<Role> GetRoles(string productId) => _roles.Values.Where(role => Matches(role.ProductId, productId));

    public IEnumerable<Permission> GetPermissions(string productId)
        => _permissions.Values.Where(permission => Matches(permission.ProductId, productId));

    public IEnumerable<GroupRole> GetGrantsOfGroup(string groupId)
        => _grants.Values.Where(grant => Matches(grant.GroupId, groupId));

    public IEnumerable<GroupRole> GetGrantsOfRole(string roleId)
        => _grants.Values.Where(grant => Matches(grant.RoleId, roleId));

    /// <summary>
    /// Every grant the user holds in exactly this organization and product.
    /// </summary>
    /// <remarks>
    /// The context is part of the query rather than a filter applied by the caller. A grant from
    /// another organization or product is never returned at all, so it cannot be used by accident.
    /// </remarks>
    public IReadOnlyList<GrantView> GetGrants(string? userId, string organizationId, string productId)
    {
        if (userId is null || !_grantsByUser.TryGetValue(userId, out var grants))
        {
            return [];
        }

        return [.. grants.Where(grant =>
            Matches(grant.OrganizationId, organizationId) && Matches(grant.ProductId, productId))];
    }

    private FrozenDictionary<string, GrantView[]> BuildGrantsByUser(AccessConfigurationTables tables)
    {
        var byUser = new Dictionary<string, List<GrantView>>(StringComparer.OrdinalIgnoreCase);

        foreach (var groupRole in tables.GroupRoles)
        {
            if (!_groups.TryGetValue(groupRole.GroupId, out var group) ||
                !_roles.TryGetValue(groupRole.RoleId, out var role))
            {
                continue;
            }

            var view = new GrantView(
                groupRole.GrantId,
                group.GroupId,
                group.Name,
                role.RoleId,
                role.Name,
                group.OrganizationId,
                group.ProductId,
                _permissionsByRole.TryGetValue(role.RoleId, out var keys)
                    ? keys.ToHashSet(StringComparer.OrdinalIgnoreCase)
                    : new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                _scopesByGrant.TryGetValue(groupRole.GrantId, out var scopes) ? scopes : []);

            if (!_membersByGroup.TryGetValue(group.GroupId, out var members))
            {
                continue;
            }

            foreach (var userId in members)
            {
                if (!byUser.TryGetValue(userId, out var list))
                {
                    list = [];
                    byUser[userId] = list;
                }

                list.Add(view);
            }
        }

        return byUser.ToFrozenDictionary(entry => entry.Key, entry => entry.Value.ToArray(), StringComparer.OrdinalIgnoreCase);
    }

    private static FrozenDictionary<string, TValue[]> GroupBy<TSource, TValue>(
        IEnumerable<TSource> source,
        Func<TSource, string> key,
        Func<TSource, TValue> value)
        => source
            .GroupBy(key, StringComparer.OrdinalIgnoreCase)
            .ToFrozenDictionary(group => group.Key, group => group.Select(value).ToArray(), StringComparer.OrdinalIgnoreCase);

    private static FrozenDictionary<string, T> Index<T>(IEnumerable<T> items, Func<T, string> key)
        => items.ToFrozenDictionary(key, StringComparer.OrdinalIgnoreCase);

    private static T? Get<T>(FrozenDictionary<string, T> index, string? key) where T : class
        => string.IsNullOrWhiteSpace(key) ? null : index.GetValueOrDefault(key);

    private static bool Matches(string? left, string? right)
        => left is not null && right is not null && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    // Joined with the ASCII unit separator, a character identifiers never contain, so that
    // ("ab", "c") and ("a", "bc") cannot collide into one membership.
    private static string MembershipKey(string userId, string organizationId)
        => userId + '' + organizationId;

    /// <summary>Same separator rule as <see cref="MembershipKey"/>, for the same reason.</summary>
    private static string DirectoryMemberKey(string directoryGroupId, string employeeId)
        => directoryGroupId + '' + employeeId;
}

/// <summary>One grant, resolved with the permissions it carries and the scope rows that belong to it.</summary>
public sealed record GrantView(
    string GrantId,
    string GroupId,
    string GroupName,
    string RoleId,
    string RoleName,
    string OrganizationId,
    string ProductId,
    IReadOnlySet<string> PermissionKeys,
    IReadOnlyList<ScopeAssignment> Scopes);
