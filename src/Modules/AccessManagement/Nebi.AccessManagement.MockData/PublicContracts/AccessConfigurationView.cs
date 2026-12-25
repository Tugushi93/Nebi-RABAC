using System.Collections.Frozen;
using Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.AccessManagement.MockData.PublicContracts;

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
    private readonly FrozenDictionary<string, Product> _products;
    private readonly FrozenDictionary<string, Permission> _permissions;
    private readonly FrozenDictionary<string, Role> _roles;
    private readonly FrozenDictionary<string, Group> _groups;
    private readonly FrozenDictionary<string, Assignment> _assignments;
    private readonly FrozenDictionary<string, Employee> _employees;
    private readonly FrozenDictionary<string, Brand> _brands;
    private readonly FrozenDictionary<string, OrganizationProductBrand> _organizationProductBrands;
    private readonly FrozenDictionary<string, Department> _departments;
    private readonly FrozenDictionary<string, DirectoryGroup> _directoryGroups;
    private readonly FrozenSet<string> _directoryGroupMembers;
    private readonly FrozenDictionary<string, OrganizationProduct> _organizationProducts;
    private readonly FrozenDictionary<string, RoleTemplate> _roleTemplates;
    private readonly FrozenDictionary<string, string[]> _permissionsByTemplate;
    private readonly FrozenDictionary<string, PlatformAdministrator> _platformAdministrators;

    private readonly FrozenDictionary<string, AssignmentView[]> _assignmentsByUser;
    private readonly FrozenDictionary<string, string[]> _membersByGroup;
    private readonly FrozenDictionary<string, string[]> _permissionsByRole;
    private readonly FrozenDictionary<string, AssignmentScope[]> _scopesByAssignment;

    /// <summary>Organization memberships by their own identifier.</summary>
    private readonly FrozenDictionary<string, OrganizationMembership> _membershipsById;

    /// <summary>The same memberships keyed by user and organization, for the API's own vocabulary.</summary>
    private readonly FrozenDictionary<string, OrganizationMembership> _membershipsByUserAndOrganization;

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
        _assignments = Index(tables.Assignments, assignment => assignment.AssignmentId);
        _employees = Index(tables.Employees, employee => employee.EmployeeId);
        _brands = Index(tables.Brands, brand => brand.BrandId);

        _organizationProductBrands = tables.OrganizationProductBrands.ToFrozenDictionary(
            link => ProductBrandKey(link.OrganizationId, link.ProductId, link.BrandId),
            link => link,
            StringComparer.OrdinalIgnoreCase);
        _departments = Index(tables.Departments, department => department.DepartmentId);
        _directoryGroups = Index(tables.DirectoryGroups, group => group.DirectoryGroupId);

        _directoryGroupMembers = tables.DirectoryGroupMembers
            .Select(member => DirectoryMemberKey(member.DirectoryGroupId, member.EmployeeId))
            .ToFrozenSet(StringComparer.OrdinalIgnoreCase);

        _organizationProducts = tables.OrganizationProducts.ToFrozenDictionary(
            link => CompositeKey(link.OrganizationId, link.ProductId),
            link => link,
            StringComparer.OrdinalIgnoreCase);

        _roleTemplates = Index(tables.RoleTemplates, template => template.TemplateRoleId);

        _permissionsByTemplate = GroupBy(
            tables.RoleTemplatePermissions, link => link.TemplateRoleId, link => link.PermissionKey);

        _platformAdministrators = Index(tables.PlatformAdministrators, administrator => administrator.UserId);

        _membershipsById = Index(tables.OrganizationMemberships, membership => membership.MembershipId);

        _membershipsByUserAndOrganization = tables.OrganizationMemberships.ToFrozenDictionary(
            membership => CompositeKey(membership.UserId, membership.OrganizationId),
            membership => membership,
            StringComparer.OrdinalIgnoreCase);

        // Group membership is a relationship between a membership and a group, so the member list
        // is resolved back to user identifiers once, here, rather than on every read.
        _membersByGroup = tables.GroupMemberships
            .Select(link => (link.GroupId, Membership: _membershipsById.GetValueOrDefault(link.OrganizationMembershipId)))
            .Where(entry => entry.Membership is not null)
            .GroupBy(entry => entry.GroupId, StringComparer.OrdinalIgnoreCase)
            .ToFrozenDictionary(
                group => group.Key,
                group => group.Select(entry => entry.Membership!.UserId).ToArray(),
                StringComparer.OrdinalIgnoreCase);

        _permissionsByRole = GroupBy(tables.RolePermissions, link => link.RoleId, link => link.PermissionKey);

        _scopesByAssignment = tables.AssignmentScopes
            .GroupBy(scope => scope.AssignmentId, StringComparer.OrdinalIgnoreCase)
            .ToFrozenDictionary(group => group.Key, group => group.ToArray(), StringComparer.OrdinalIgnoreCase);

        _assignmentsByUser = BuildAssignmentsByUser(tables);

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

    public Assignment? FindAssignment(string? assignmentId) => Get(_assignments, assignmentId);

    public Employee? FindEmployee(string? employeeId) => Get(_employees, employeeId);

    public Brand? FindBrand(string? brandId) => Get(_brands, brandId);

    /// <summary>Every brand of one organization, active or not.</summary>
    public IEnumerable<Brand> GetBrands(string organizationId)
        => _brands.Values.Where(brand => Matches(brand.OrganizationId, organizationId));

    /// <summary>The brand's availability row in one product of its organization, active or not.</summary>
    public OrganizationProductBrand? FindOrganizationProductBrand(string? organizationId, string? productId, string? brandId)
        => organizationId is not null && productId is not null && brandId is not null
            ? _organizationProductBrands.GetValueOrDefault(ProductBrandKey(organizationId, productId, brandId))
            : null;

    /// <summary>Every availability row of one product in one organization.</summary>
    public IEnumerable<OrganizationProductBrand> GetOrganizationProductBrands(string organizationId, string productId)
        => _organizationProductBrands.Values.Where(link =>
            Matches(link.OrganizationId, organizationId) && Matches(link.ProductId, productId));

    /// <summary>
    /// True when the brand belongs to the organization, is active, and is enabled for the product
    /// there.
    /// </summary>
    /// <remarks>
    /// Every half is required. The brand's own status is platform-wide; the availability row is
    /// per product. The engine asks this for every Brand target, including one reached through
    /// AllBrandsOfOrganization, which is a wildcard over available brands only.
    /// </remarks>
    public bool IsBrandAvailable(string? organizationId, string? productId, string? brandId)
        => FindBrand(brandId) is { Status: EntityStatus.Active } brand &&
           Matches(brand.OrganizationId, organizationId) &&
           FindOrganizationProductBrand(organizationId, productId, brandId) is { Status: EntityStatus.Active };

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

    /// <summary>True only for a membership row that exists and is active.</summary>
    public bool IsActiveMember(string? userId, string? organizationId)
        => FindMembership(userId, organizationId) is { Status: EntityStatus.Active };

    /// <summary>
    /// The membership of one user in one organization, active or not.
    /// </summary>
    /// <remarks>
    /// The API speaks in user and organization identifiers; the model stores group membership
    /// against the membership's own identifier. This is the one place that translation happens,
    /// so no caller has to know the membership identifier exists.
    /// </remarks>
    public OrganizationMembership? FindMembership(string? userId, string? organizationId)
        => userId is not null && organizationId is not null
            ? _membershipsByUserAndOrganization.GetValueOrDefault(CompositeKey(userId, organizationId))
            : null;

    /// <summary>The membership with this identifier, whichever user and organization it joins.</summary>
    public OrganizationMembership? FindMembership(string? membershipId) => Get(_membershipsById, membershipId);

    /// <summary>Every membership of one user, across organizations.</summary>
    public IEnumerable<OrganizationMembership> GetMembershipsOfUser(string userId)
        => _membershipsById.Values.Where(membership => Matches(membership.UserId, userId));

    /// <summary>Every membership of one organization.</summary>
    public IEnumerable<OrganizationMembership> GetMembershipsOfOrganization(string organizationId)
        => _membershipsById.Values.Where(membership => Matches(membership.OrganizationId, organizationId));

    public IReadOnlyList<string> GetGroupMembers(string groupId)
        => _membersByGroup.TryGetValue(groupId, out var members) ? members : [];

    public IReadOnlyList<string> GetRolePermissions(string roleId)
        => _permissionsByRole.TryGetValue(roleId, out var keys) ? keys : [];

    public IReadOnlyList<AssignmentScope> GetAssignmentScopes(string assignmentId)
        => _scopesByAssignment.TryGetValue(assignmentId, out var scopes) ? scopes : [];

    public IEnumerable<Group> GetGroups(string productId, string organizationId)
        => _groups.Values.Where(group =>
            Matches(group.ProductId, productId) && Matches(group.OrganizationId, organizationId));

    /// <summary>
    /// The roles of one product owned by one organization.
    /// </summary>
    /// <remarks>
    /// The organization is part of the query rather than a filter the caller is trusted to apply.
    /// A role of another organization is never returned, so it cannot be read, renamed, deleted or
    /// have its permissions changed through any operation that starts here.
    /// </remarks>
    public IEnumerable<Role> GetRoles(string productId, string organizationId)
        => _roles.Values.Where(role =>
            Matches(role.ProductId, productId) && Matches(role.OrganizationId, organizationId));

    /// <summary>Every role of one organization, across products. For platform reads only.</summary>
    public IEnumerable<Role> GetRolesOfOrganization(string organizationId)
        => _roles.Values.Where(role => Matches(role.OrganizationId, organizationId));

    /// <summary>
    /// True when the product is both globally active and enabled for this organization.
    /// </summary>
    /// <remarks>
    /// Both halves are required. A globally retired product authorizes nobody anywhere; a product
    /// an organization was never given authorizes nobody there, however complete the rest of the
    /// RBAC chain is.
    /// </remarks>
    public bool IsProductEnabledForOrganization(string? organizationId, string? productId)
        => organizationId is not null &&
           productId is not null &&
           FindProduct(productId) is { Status: EntityStatus.Active } &&
           _organizationProducts.TryGetValue(CompositeKey(organizationId, productId), out var link) &&
           link.Status == EntityStatus.Active;

    /// <summary>The organization-product row as configured, active or not.</summary>
    public OrganizationProduct? FindOrganizationProduct(string? organizationId, string? productId)
        => organizationId is not null && productId is not null
            ? _organizationProducts.GetValueOrDefault(CompositeKey(organizationId, productId))
            : null;

    public IEnumerable<OrganizationProduct> GetOrganizationProducts(string organizationId)
        => _organizationProducts.Values.Where(link => Matches(link.OrganizationId, organizationId));

    public RoleTemplate? FindRoleTemplate(string? templateRoleId) => Get(_roleTemplates, templateRoleId);

    public IEnumerable<RoleTemplate> GetRoleTemplates(string productId)
        => _roleTemplates.Values.Where(template => Matches(template.ProductId, productId));

    public IReadOnlyList<string> GetRoleTemplatePermissions(string templateRoleId)
        => _permissionsByTemplate.TryGetValue(templateRoleId, out var keys) ? keys : [];

    /// <summary>
    /// True only for a platform administrator row that exists and is active.
    /// </summary>
    /// <remarks>
    /// Read by the administrative authorizer and by nothing else. The decision engine does not
    /// call this: platform authority is administrative and confers no product permission.
    /// </remarks>
    public bool IsPlatformAdministrator(string? userId)
        => userId is not null &&
           _platformAdministrators.TryGetValue(userId, out var administrator) &&
           administrator.Status == EntityStatus.Active &&
           FindUser(userId) is { Status: EntityStatus.Active };

    public IEnumerable<PlatformAdministrator> GetPlatformAdministrators() => _platformAdministrators.Values;

    public IEnumerable<Permission> GetPermissions(string productId)
        => _permissions.Values.Where(permission => Matches(permission.ProductId, productId));

    public IEnumerable<Assignment> GetAssignmentsOfGroup(string groupId)
        => _assignments.Values.Where(assignment => Matches(assignment.GroupId, groupId));

    public IEnumerable<Assignment> GetAssignmentsOfRole(string roleId)
        => _assignments.Values.Where(assignment => Matches(assignment.RoleId, roleId));

    /// <summary>
    /// Every assignment the user holds in exactly this organization and product.
    /// </summary>
    /// <remarks>
    /// The context is part of the query rather than a filter applied by the caller. An assignment
    /// from another organization or product is never returned at all, so it cannot be used by
    /// accident. One dictionary hit and a filter over what this user actually holds — the walk
    /// through membership, group and role was done once at commit time.
    /// </remarks>
    public IReadOnlyList<AssignmentView> GetAssignments(string? userId, string organizationId, string productId)
    {
        if (userId is null || !_assignmentsByUser.TryGetValue(userId, out var assignments))
        {
            return [];
        }

        return [.. assignments.Where(assignment =>
            Matches(assignment.OrganizationId, organizationId) && Matches(assignment.ProductId, productId))];
    }

    /// <summary>
    /// Resolves every assignment each user holds, once per commit.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is the whole of the User → Membership → GroupMembership → Group → Assignment → Role
    /// → Permission walk, done here so that a decision does not repeat it. A decision then costs
    /// one dictionary hit plus a filter over the handful of assignments that user actually holds.
    /// </para>
    /// <para>
    /// There is deliberately no other way in. Nothing builds an index from a user to a role or
    /// from a user to a permission, because no such relationship exists: if a user holds nothing
    /// through a group, they hold nothing.
    /// </para>
    /// </remarks>
    private FrozenDictionary<string, AssignmentView[]> BuildAssignmentsByUser(AccessConfigurationTables tables)
    {
        var byUser = new Dictionary<string, List<AssignmentView>>(StringComparer.OrdinalIgnoreCase);

        foreach (var assignment in tables.Assignments)
        {
            if (!_groups.TryGetValue(assignment.GroupId, out var group) ||
                !_roles.TryGetValue(assignment.RoleId, out var role))
            {
                continue;
            }

            // Ownership, re-checked where the assignment is actually resolved. Validation refuses
            // to publish an assignment whose organization, group and role disagree, so this can
            // only fire if something bypassed it — and then the assignment is dropped rather than
            // honoured. An assignment is the unit that gives access; this is the last place to be
            // sure it gives it inside one organization and one product.
            if (!Matches(group.OrganizationId, role.OrganizationId) ||
                !Matches(group.OrganizationId, assignment.OrganizationId) ||
                !Matches(group.ProductId, role.ProductId))
            {
                continue;
            }

            if (!_membersByGroup.TryGetValue(group.GroupId, out var members))
            {
                continue;
            }

            var view = new AssignmentView(
                assignment.AssignmentId,
                group.GroupId,
                group.Name,
                role.RoleId,
                role.Name,
                assignment.OrganizationId,
                group.ProductId,
                _permissionsByRole.TryGetValue(role.RoleId, out var keys)
                    ? keys.ToHashSet(StringComparer.OrdinalIgnoreCase)
                    : new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                _scopesByAssignment.TryGetValue(assignment.AssignmentId, out var scopes) ? scopes : []);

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
    // ("ab", "c") and ("a", "bc") cannot collide into one key.
    private static string CompositeKey(string left, string right)
        => left + '' + right;

    /// <summary>Same separator rule as <see cref="CompositeKey"/>, for the same reason.</summary>
    private static string ProductBrandKey(string organizationId, string productId, string brandId)
        => organizationId + '' + productId + '' + brandId;

    private static string DirectoryMemberKey(string directoryGroupId, string employeeId)
        => directoryGroupId + '' + employeeId;
}

/// <summary>
/// One assignment, resolved with the permissions it carries and the scope rows that belong to it.
/// </summary>
/// <remarks>
/// Built once per commit. This is what a decision is evaluated against: one object holding both
/// halves of the same-assignment invariant, so the engine cannot accidentally pair a permission
/// from here with a scope row from somewhere else.
/// </remarks>
public sealed record AssignmentView(
    string AssignmentId,
    string GroupId,
    string GroupName,
    string RoleId,
    string RoleName,
    string OrganizationId,
    string ProductId,
    IReadOnlySet<string> PermissionKeys,
    IReadOnlyList<AssignmentScope> Scopes);
