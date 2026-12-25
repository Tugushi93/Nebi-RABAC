using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.UnitTests.Engine;
using AmEntities = Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.Authorization.UnitTests.Builders;

/// <summary>
/// Builds one controlled access configuration, row by row, for the real engine to decide over.
/// </summary>
/// <remarks>
/// <para>
/// Nothing here knows how the engine decides. The builder produces the same
/// <see cref="AccessConfigurationTables"/> the platform seed produces, the real store validates
/// and publishes them, and the real engine reads them through the real adapter. What a test
/// expects comes from the business rules, never from this class.
/// </para>
/// <para>
/// Identifiers are the caller's. The only convention is the membership identifier, which the
/// model needs to join a user to a group: <see cref="MembershipId"/>.
/// </para>
/// </remarks>
internal sealed class AccessConfigurationBuilder
{
    private readonly List<AmEntities.User> _users = [];
    private readonly List<AmEntities.Organization> _organizations = [];
    private readonly List<AmEntities.OrganizationMembership> _memberships = [];
    private readonly List<AmEntities.Product> _products = [];
    private readonly List<AmEntities.OrganizationProduct> _organizationProducts = [];
    private readonly List<AmEntities.Permission> _permissions = [];
    private readonly List<AmEntities.Role> _roles = [];
    private readonly List<AmEntities.RolePermission> _rolePermissions = [];
    private readonly List<AmEntities.Group> _groups = [];
    private readonly List<AmEntities.GroupMembership> _groupMemberships = [];
    private readonly List<AmEntities.Assignment> _assignments = [];
    private readonly List<AmEntities.AssignmentScope> _scopes = [];
    private readonly List<AmEntities.Department> _departments = [];
    private readonly List<AmEntities.Employee> _employees = [];
    private readonly List<AmEntities.DirectoryGroup> _directoryGroups = [];
    private readonly List<AmEntities.DirectoryGroupMember> _directoryGroupMembers = [];
    private readonly List<AmEntities.Brand> _brands = [];
    private readonly List<AmEntities.OrganizationProductBrand> _organizationProductBrands = [];

    private int _scopeCounter;

    public static string MembershipId(string userId, string organizationId) => $"mem-{userId}-{organizationId}";

    // ---- identity and context ------------------------------------------------------------------

    public AccessConfigurationBuilder User(string userId, bool active = true)
    {
        _users.Add(new AmEntities.User(userId, userId, Status(active)));
        return this;
    }

    public AccessConfigurationBuilder Organization(string organizationId, bool active = true)
    {
        _organizations.Add(new AmEntities.Organization(organizationId, organizationId, Status(active)));
        return this;
    }

    public AccessConfigurationBuilder Member(string userId, string organizationId, bool active = true)
    {
        _memberships.Add(new AmEntities.OrganizationMembership(
            MembershipId(userId, organizationId), userId, organizationId, Status(active)));
        return this;
    }

    public AccessConfigurationBuilder Product(
        string productId,
        bool active = true,
        AmEntities.AuthorizationMode mode = AmEntities.AuthorizationMode.StandardRbac)
    {
        _products.Add(new AmEntities.Product(productId, productId, mode, Status(active)));
        return this;
    }

    public AccessConfigurationBuilder Enable(string organizationId, string productId, bool active = true)
    {
        _organizationProducts.Add(new AmEntities.OrganizationProduct(organizationId, productId, Status(active)));
        return this;
    }

    // ---- the RBAC chain ----------------------------------------------------------------------------

    public AccessConfigurationBuilder Permission(
        string permissionKey,
        string productId,
        AmEntities.ScopeDimension dimension = AmEntities.ScopeDimension.None,
        bool active = true)
    {
        _permissions.Add(new AmEntities.Permission(permissionKey, productId, dimension, Status(active)));
        return this;
    }

    public AccessConfigurationBuilder Role(string roleId, string organizationId, string productId, params string[] permissionKeys)
    {
        _roles.Add(new AmEntities.Role(roleId, roleId, productId, organizationId));
        _rolePermissions.AddRange(permissionKeys.Select(key => new AmEntities.RolePermission(roleId, key)));
        return this;
    }

    /// <summary>Flips an existing account in place.</summary>
    public AccessConfigurationBuilder SetUserStatus(string userId, bool active)
    {
        var index = _users.FindIndex(candidate => candidate.UserId == userId);
        _users[index] = _users[index] with { Status = Status(active) };
        return this;
    }

    /// <summary>Flips an existing membership in place; the store holds one row per user and organization.</summary>
    public AccessConfigurationBuilder SetMembership(string userId, string organizationId, bool active)
    {
        var index = _memberships.FindIndex(candidate => candidate.UserId == userId && candidate.OrganizationId == organizationId);
        _memberships[index] = _memberships[index] with { Status = Status(active) };
        return this;
    }

    /// <summary>Flips an existing subscription in place; the store holds one row per organization and product.</summary>
    public AccessConfigurationBuilder SetEnablement(string organizationId, string productId, bool active)
    {
        var index = _organizationProducts.FindIndex(candidate => candidate.OrganizationId == organizationId && candidate.ProductId == productId);
        _organizationProducts[index] = _organizationProducts[index] with { Status = Status(active) };
        return this;
    }

    /// <summary>Retires a catalog entry in place: the key stays known and becomes inactive.</summary>
    public AccessConfigurationBuilder RetirePermission(string permissionKey)
    {
        var index = _permissions.FindIndex(candidate => candidate.PermissionKey == permissionKey);
        _permissions[index] = _permissions[index] with { Status = AmEntities.EntityStatus.Disabled };
        return this;
    }

    public AccessConfigurationBuilder RolePermission(string roleId, string permissionKey)
    {
        _rolePermissions.Add(new AmEntities.RolePermission(roleId, permissionKey));
        return this;
    }

    /// <summary>A group of one organization and product, with the named users as members.</summary>
    /// <remarks>Every member must hold a membership of the group's organization: that is the model, not a convenience.</remarks>
    public AccessConfigurationBuilder Group(string groupId, string organizationId, string productId, params string[] userIds)
    {
        _groups.Add(new AmEntities.Group(groupId, groupId, productId, organizationId));
        _groupMemberships.AddRange(userIds.Select(userId => new AmEntities.GroupMembership(MembershipId(userId, organizationId), groupId)));
        return this;
    }

    public AccessConfigurationBuilder GroupMember(string groupId, string userId)
    {
        var group = _groups.Single(candidate => candidate.GroupId == groupId);
        _groupMemberships.Add(new AmEntities.GroupMembership(MembershipId(userId, group.OrganizationId), groupId));
        return this;
    }

    /// <summary>An assignment of a role to a group, in the group's organization, with optional scope rows.</summary>
    public AccessConfigurationBuilder Assign(string assignmentId, string groupId, string roleId, params (ScopeKind Kind, string? Value)[] scopes)
    {
        var group = _groups.Single(candidate => candidate.GroupId == groupId);
        _assignments.Add(new AmEntities.Assignment(assignmentId, group.OrganizationId, groupId, roleId));

        foreach (var (kind, value) in scopes)
        {
            Scope(assignmentId, kind, value);
        }

        return this;
    }

    public AccessConfigurationBuilder Scope(string assignmentId, ScopeKind kind, string? value = null, string? scopeId = null)
    {
        _scopes.Add(new AmEntities.AssignmentScope(
            scopeId ?? $"scope-{++_scopeCounter}-{assignmentId}", assignmentId, Map(kind), value));
        return this;
    }

    // ---- what scope is evaluated against --------------------------------------------------------

    public AccessConfigurationBuilder Department(string departmentId, string organizationId)
    {
        _departments.Add(new AmEntities.Department(departmentId, organizationId, departmentId));
        return this;
    }

    public AccessConfigurationBuilder Employee(string employeeId, string organizationId, string departmentId, string? userId = null)
    {
        _employees.Add(new AmEntities.Employee(employeeId, organizationId, departmentId, employeeId, userId));
        return this;
    }

    /// <summary>A prepared directory group with exactly the named employees, as the directory published it.</summary>
    public AccessConfigurationBuilder DirectoryGroup(
        string directoryGroupId,
        string organizationId,
        AmEntities.DirectoryGroupKind kind,
        params string[] employeeIds)
    {
        _directoryGroups.Add(new AmEntities.DirectoryGroup(directoryGroupId, organizationId, directoryGroupId, kind));
        _directoryGroupMembers.AddRange(employeeIds.Select(employeeId => new AmEntities.DirectoryGroupMember(directoryGroupId, employeeId)));
        return this;
    }

    public AccessConfigurationBuilder DirectoryGroupMember(string directoryGroupId, string employeeId)
    {
        _directoryGroupMembers.Add(new AmEntities.DirectoryGroupMember(directoryGroupId, employeeId));
        return this;
    }

    /// <summary>A brand of the organization, available in the named products from the start.</summary>
    /// <remarks>
    /// Existence and status are the platform's; availability per product is a separate row. A
    /// brand created with no products exists and is reached by nothing until it is given to one.
    /// </remarks>
    public AccessConfigurationBuilder Brand(string brandId, string organizationId, params string[] productIds)
        => Brand(brandId, organizationId, active: true, productIds);

    public AccessConfigurationBuilder Brand(string brandId, string organizationId, bool active, params string[] productIds)
    {
        _brands.Add(new AmEntities.Brand(brandId, organizationId, brandId, Status(active)));
        _organizationProductBrands.AddRange(productIds.Select(productId =>
            new AmEntities.OrganizationProductBrand(organizationId, productId, brandId, AmEntities.EntityStatus.Active)));
        return this;
    }

    /// <summary>Gives an existing brand to a product, or switches its availability there off.</summary>
    public AccessConfigurationBuilder BrandInProduct(string brandId, string productId, bool active = true)
    {
        var brand = _brands.Single(candidate => candidate.BrandId == brandId);
        _organizationProductBrands.RemoveAll(link => link.BrandId == brandId && link.ProductId == productId);
        _organizationProductBrands.Add(new AmEntities.OrganizationProductBrand(brand.OrganizationId, productId, brandId, Status(active)));
        return this;
    }

    public AccessConfigurationBuilder DisableBrand(string brandId)
    {
        var index = _brands.FindIndex(candidate => candidate.BrandId == brandId);
        _brands[index] = _brands[index] with { Status = AmEntities.EntityStatus.Disabled };
        return this;
    }

    public AccessConfigurationBuilder EnableBrand(string brandId)
    {
        var index = _brands.FindIndex(candidate => candidate.BrandId == brandId);
        _brands[index] = _brands[index] with { Status = AmEntities.EntityStatus.Active };
        return this;
    }

    // ---- taking rows away: what an administrator's removal leaves behind ---------------------------

    public AccessConfigurationBuilder RemoveAssignment(string assignmentId)
    {
        _assignments.RemoveAll(assignment => assignment.AssignmentId == assignmentId);
        _scopes.RemoveAll(scope => scope.AssignmentId == assignmentId);
        return this;
    }

    public AccessConfigurationBuilder RemoveScopes(string assignmentId)
    {
        _scopes.RemoveAll(scope => scope.AssignmentId == assignmentId);
        return this;
    }

    public AccessConfigurationBuilder RemoveScope(string assignmentId, ScopeKind kind, string? value)
    {
        _scopes.RemoveAll(scope => scope.AssignmentId == assignmentId && scope.Kind == Map(kind) && scope.Value == value);
        return this;
    }

    public AccessConfigurationBuilder RemoveGroupMember(string groupId, string userId)
    {
        var group = _groups.Single(candidate => candidate.GroupId == groupId);
        _groupMemberships.RemoveAll(link => link.GroupId == groupId && link.OrganizationMembershipId == MembershipId(userId, group.OrganizationId));
        return this;
    }

    public AccessConfigurationBuilder RemoveGroup(string groupId)
    {
        _groups.RemoveAll(group => group.GroupId == groupId);
        _groupMemberships.RemoveAll(link => link.GroupId == groupId);

        foreach (var assignment in _assignments.Where(assignment => assignment.GroupId == groupId).ToArray())
        {
            RemoveAssignment(assignment.AssignmentId);
        }

        return this;
    }

    public AccessConfigurationBuilder RemoveRolePermission(string roleId, string permissionKey)
    {
        _rolePermissions.RemoveAll(link => link.RoleId == roleId && link.PermissionKey == permissionKey);
        return this;
    }

    public AccessConfigurationBuilder RemoveRole(string roleId)
    {
        _roles.RemoveAll(role => role.RoleId == roleId);
        _rolePermissions.RemoveAll(link => link.RoleId == roleId);

        foreach (var assignment in _assignments.Where(assignment => assignment.RoleId == roleId).ToArray())
        {
            RemoveAssignment(assignment.AssignmentId);
        }

        return this;
    }

    public AccessConfigurationBuilder RemoveDirectoryGroupMember(string directoryGroupId, string employeeId)
    {
        _directoryGroupMembers.RemoveAll(member => member.DirectoryGroupId == directoryGroupId && member.EmployeeId == employeeId);
        return this;
    }

    public AccessConfigurationBuilder RemoveBrand(string brandId)
    {
        _brands.RemoveAll(brand => brand.BrandId == brandId);
        _organizationProductBrands.RemoveAll(link => link.BrandId == brandId);
        _scopes.RemoveAll(scope => scope.Kind == AmEntities.ScopeKind.Brand && scope.Value == brandId);
        return this;
    }

    public AccessConfigurationBuilder RemoveEnablement(string organizationId, string productId)
    {
        _organizationProducts.RemoveAll(link => link.OrganizationId == organizationId && link.ProductId == productId);
        return this;
    }

    // ---- the same configuration in another order ----------------------------------------------------

    /// <summary>
    /// The same rows with every table reversed. The configuration is a set; a decision that
    /// depended on the order rows were listed in would be a decision that depended on an accident.
    /// </summary>
    public AccessConfigurationTables BuildReversed()
    {
        var tables = Build();

        return tables with
        {
            Users = [.. tables.Users.Reverse()],
            Organizations = [.. tables.Organizations.Reverse()],
            OrganizationMemberships = [.. tables.OrganizationMemberships.Reverse()],
            Products = [.. tables.Products.Reverse()],
            OrganizationProducts = [.. tables.OrganizationProducts.Reverse()],
            Permissions = [.. tables.Permissions.Reverse()],
            Roles = [.. tables.Roles.Reverse()],
            RolePermissions = [.. tables.RolePermissions.Reverse()],
            Groups = [.. tables.Groups.Reverse()],
            GroupMemberships = [.. tables.GroupMemberships.Reverse()],
            Assignments = [.. tables.Assignments.Reverse()],
            AssignmentScopes = [.. tables.AssignmentScopes.Reverse()],
            Departments = [.. tables.Departments.Reverse()],
            Employees = [.. tables.Employees.Reverse()],
            DirectoryGroups = [.. tables.DirectoryGroups.Reverse()],
            DirectoryGroupMembers = [.. tables.DirectoryGroupMembers.Reverse()],
            Brands = [.. tables.Brands.Reverse()],
            OrganizationProductBrands = [.. tables.OrganizationProductBrands.Reverse()]
        };
    }

    /// <summary>The same rows, each table in a deterministic pseudo-random order for the given seed.</summary>
    public AccessConfigurationTables BuildShuffled(int seed)
    {
        var tables = Build();
        var random = new Random(seed);

        IReadOnlyList<T> Shuffle<T>(IReadOnlyList<T> rows)
        {
            var copy = rows.ToArray();

            for (var index = copy.Length - 1; index > 0; index--)
            {
                var other = random.Next(index + 1);
                (copy[index], copy[other]) = (copy[other], copy[index]);
            }

            return copy;
        }

        return tables with
        {
            OrganizationMemberships = Shuffle(tables.OrganizationMemberships),
            Permissions = Shuffle(tables.Permissions),
            Roles = Shuffle(tables.Roles),
            RolePermissions = Shuffle(tables.RolePermissions),
            Groups = Shuffle(tables.Groups),
            GroupMemberships = Shuffle(tables.GroupMemberships),
            Assignments = Shuffle(tables.Assignments),
            AssignmentScopes = Shuffle(tables.AssignmentScopes),
            Employees = Shuffle(tables.Employees),
            DirectoryGroupMembers = Shuffle(tables.DirectoryGroupMembers),
            Brands = Shuffle(tables.Brands),
            OrganizationProductBrands = Shuffle(tables.OrganizationProductBrands)
        };
    }

    public AccessConfigurationTables Build() => new()
    {
        Users = [.. _users],
        Organizations = [.. _organizations],
        OrganizationMemberships = [.. _memberships],
        Products = [.. _products],
        OrganizationProducts = [.. _organizationProducts],
        Permissions = [.. _permissions],
        Roles = [.. _roles],
        RolePermissions = [.. _rolePermissions],
        Groups = [.. _groups],
        GroupMemberships = [.. _groupMemberships],
        Assignments = [.. _assignments],
        AssignmentScopes = [.. _scopes],
        Departments = [.. _departments],
        Employees = [.. _employees],
        DirectoryGroups = [.. _directoryGroups],
        DirectoryGroupMembers = [.. _directoryGroupMembers],
        Brands = [.. _brands],
        OrganizationProductBrands = [.. _organizationProductBrands]
    };

    /// <summary>The real engine over this configuration, composed the way the host composes it.</summary>
    public IAuthorizationDecisionService Engine() => TestEngine.Create(Build());

    private static AmEntities.EntityStatus Status(bool active)
        => active ? AmEntities.EntityStatus.Active : AmEntities.EntityStatus.Disabled;

    private static AmEntities.ScopeKind Map(ScopeKind kind) => kind switch
    {
        ScopeKind.Person => AmEntities.ScopeKind.Person,
        ScopeKind.DirectoryGroup => AmEntities.ScopeKind.DirectoryGroup,
        ScopeKind.EveryoneInOrganization => AmEntities.ScopeKind.EveryoneInOrganization,
        ScopeKind.Self => AmEntities.ScopeKind.Self,
        ScopeKind.Brand => AmEntities.ScopeKind.Brand,
        ScopeKind.AllBrandsOfOrganization => AmEntities.ScopeKind.AllBrandsOfOrganization,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "The test builder knows no such scope kind.")
    };
}

/// <summary>Asking the engine, in the words a gateway uses.</summary>
internal static class Decisions
{
    public static AuthorizationDecisionInput Ask(
        string userId,
        string organizationId,
        string productId,
        string permissionKey,
        string? targetType = null,
        string? targetId = null) => new()
        {
            UserId = userId,
            OrganizationId = organizationId,
            ProductId = productId,
            PermissionKey = permissionKey,
            TargetType = targetType,
            TargetId = targetId
        };

    public static AuthorizationDecisionResult Decide(
        this IAuthorizationDecisionService engine,
        string userId,
        string organizationId,
        string productId,
        string permissionKey,
        string? targetType = null,
        string? targetId = null)
        => engine.Decide(Ask(userId, organizationId, productId, permissionKey, targetType, targetId));

    public static AuthorizationDecisionResult Person(
        this IAuthorizationDecisionService engine,
        string userId,
        string organizationId,
        string productId,
        string permissionKey,
        string employeeId)
        => engine.Decide(Ask(userId, organizationId, productId, permissionKey, "Person", employeeId));

    public static AuthorizationDecisionResult Brand(
        this IAuthorizationDecisionService engine,
        string userId,
        string organizationId,
        string productId,
        string permissionKey,
        string brandId)
        => engine.Decide(Ask(userId, organizationId, productId, permissionKey, "Brand", brandId));
}
