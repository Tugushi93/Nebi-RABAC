using Nebi.AccessManagement.Core.Domain.Entities;

namespace Nebi.AccessManagement.Core.Domain.Services;

/// <summary>
/// The invariants every published configuration has to satisfy.
/// </summary>
/// <remarks>
/// <para>
/// This runs on the draft before it is published, so an invalid relationship cannot enter the
/// store at all. Use cases check their own preconditions and return a useful message; this is the
/// backstop that makes "the published configuration is always valid" a property rather than a
/// hope.
/// </para>
/// <para>
/// The isolation rules are the important ones. A role of one product granted through a group of
/// another, a permission of one product attached to a role of another, or a user placed in a
/// group of an organization they do not belong to would each quietly cross a boundary the whole
/// design exists to hold.
/// </para>
/// </remarks>
internal static class AccessConfigurationValidator
{
    public static IReadOnlyList<string> Validate(AccessConfigurationDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);

        var errors = new List<string>();

        var users = Unique(draft.Users.Select(user => user.UserId), "User", errors);
        var organizations = Unique(draft.Organizations.Select(o => o.OrganizationId), "Organization", errors);
        var products = Unique(draft.Products.Select(product => product.ProductId), "Product", errors);
        var permissions = draft.Permissions.ToDictionary(p => p.PermissionKey, StringComparer.OrdinalIgnoreCase);
        var roles = draft.Roles.ToDictionary(role => role.RoleId, StringComparer.OrdinalIgnoreCase);
        var groups = draft.Groups.ToDictionary(group => group.GroupId, StringComparer.OrdinalIgnoreCase);
        var grants = draft.GroupRoles.ToDictionary(grant => grant.GrantId, StringComparer.OrdinalIgnoreCase);
        var departments = draft.Departments.ToDictionary(d => d.DepartmentId, StringComparer.OrdinalIgnoreCase);
        var employees = draft.Employees.ToDictionary(e => e.EmployeeId, StringComparer.OrdinalIgnoreCase);
        var brands = draft.Brands.ToDictionary(brand => brand.BrandId, StringComparer.OrdinalIgnoreCase);
        var directoryGroups = draft.DirectoryGroups.ToDictionary(g => g.DirectoryGroupId, StringComparer.OrdinalIgnoreCase);

        Unique(draft.Groups.Select(group => group.GroupId), "Group", errors);
        Unique(draft.Roles.Select(role => role.RoleId), "Role", errors);
        Unique(draft.GroupRoles.Select(grant => grant.GrantId), "Grant", errors);
        Unique(draft.Permissions.Select(p => p.PermissionKey), "Permission", errors);
        Unique(draft.ScopeAssignments.Select(scope => scope.ScopeId), "ScopeAssignment", errors);
        Unique(draft.DirectoryGroups.Select(group => group.DirectoryGroupId), "DirectoryGroup", errors);

        var memberships = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var membership in draft.OrganizationMemberships)
        {
            Require(users, membership.UserId, "OrganizationMembership", "user", errors);
            Require(organizations, membership.OrganizationId, "OrganizationMembership", "organization", errors);

            if (membership.Status == EntityStatus.Active)
            {
                memberships.Add(membership.UserId + "" + membership.OrganizationId);
            }
        }

        foreach (var group in draft.Groups)
        {
            Require(products, group.ProductId, $"Group({group.GroupId})", "product", errors);
            Require(organizations, group.OrganizationId, $"Group({group.GroupId})", "organization", errors);
        }

        foreach (var role in draft.Roles)
        {
            Require(products, role.ProductId, $"Role({role.RoleId})", "product", errors);
        }

        foreach (var permission in draft.Permissions)
        {
            Require(products, permission.ProductId, $"Permission({permission.PermissionKey})", "product", errors);
        }

        ValidateGroupMemberships(draft, users, groups, memberships, errors);
        ValidateRolePermissions(draft, roles, permissions, errors);
        ValidateGrants(draft, groups, roles, errors);
        ValidateDirectoryGroups(draft, organizations, employees, errors);
        ValidateScopes(draft, grants, groups, directoryGroups, employees, brands, errors);

        foreach (var employee in draft.Employees)
        {
            Require(organizations, employee.OrganizationId, $"Employee({employee.EmployeeId})", "organization", errors);

            if (departments.TryGetValue(employee.DepartmentId, out var department) &&
                !Matches(department.OrganizationId, employee.OrganizationId))
            {
                errors.Add(
                    $"Employee({employee.EmployeeId}): department '{employee.DepartmentId}' belongs to " +
                    $"organization '{department.OrganizationId}', not '{employee.OrganizationId}'.");
            }
            else if (!departments.ContainsKey(employee.DepartmentId))
            {
                errors.Add($"Employee({employee.EmployeeId}): references department '{employee.DepartmentId}', which does not exist.");
            }
        }

        return errors;
    }

    private static void ValidateGroupMemberships(
        AccessConfigurationDraft draft,
        IReadOnlySet<string> users,
        IReadOnlyDictionary<string, Group> groups,
        IReadOnlySet<string> activeMemberships,
        List<string> errors)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var link in draft.UserGroups)
        {
            var label = $"UserGroup({link.UserId} in {link.GroupId})";

            Require(users, link.UserId, label, "user", errors);

            if (!groups.TryGetValue(link.GroupId, out var group))
            {
                errors.Add($"{label}: references group '{link.GroupId}', which does not exist.");
                continue;
            }

            if (!seen.Add(link.UserId + "" + link.GroupId))
            {
                errors.Add($"{label}: duplicate membership.");
            }

            // Organization isolation. A group grants access inside its organization, so placing
            // someone in it who does not belong to that organization would hand them access
            // across a boundary nothing else in the system would stop.
            if (!activeMemberships.Contains(link.UserId + "" + group.OrganizationId))
            {
                errors.Add(
                    $"{label}: the user has no active membership of organization '{group.OrganizationId}', " +
                    "which the group belongs to.");
            }
        }
    }

    private static void ValidateRolePermissions(
        AccessConfigurationDraft draft,
        IReadOnlyDictionary<string, Role> roles,
        IReadOnlyDictionary<string, Permission> permissions,
        List<string> errors)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var link in draft.RolePermissions)
        {
            var label = $"RolePermission({link.RoleId} -> {link.PermissionKey})";

            if (!roles.TryGetValue(link.RoleId, out var role))
            {
                errors.Add($"{label}: references role '{link.RoleId}', which does not exist.");
                continue;
            }

            if (!permissions.TryGetValue(link.PermissionKey, out var permission))
            {
                errors.Add($"{label}: references permission '{link.PermissionKey}', which does not exist.");
                continue;
            }

            if (!seen.Add(link.RoleId + "" + link.PermissionKey))
            {
                errors.Add($"{label}: duplicate assignment.");
            }

            // Product isolation. A permission of one product attached to a role of another would
            // let the role be spent outside the product that defined the key.
            if (!Matches(role.ProductId, permission.ProductId))
            {
                errors.Add(
                    $"{label}: role belongs to product '{role.ProductId}' but permission belongs to " +
                    $"product '{permission.ProductId}'.");
            }
        }
    }

    private static void ValidateGrants(
        AccessConfigurationDraft draft,
        IReadOnlyDictionary<string, Group> groups,
        IReadOnlyDictionary<string, Role> roles,
        List<string> errors)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var grant in draft.GroupRoles)
        {
            var label = $"Grant({grant.GrantId})";

            if (!groups.TryGetValue(grant.GroupId, out var group))
            {
                errors.Add($"{label}: references group '{grant.GroupId}', which does not exist.");
                continue;
            }

            if (!roles.TryGetValue(grant.RoleId, out var role))
            {
                errors.Add($"{label}: references role '{grant.RoleId}', which does not exist.");
                continue;
            }

            if (!seen.Add(grant.GroupId + "" + grant.RoleId))
            {
                errors.Add($"{label}: role '{grant.RoleId}' is already assigned to group '{grant.GroupId}'.");
            }

            // Product isolation again, at the point where access is actually granted.
            if (!Matches(group.ProductId, role.ProductId))
            {
                errors.Add(
                    $"{label}: group belongs to product '{group.ProductId}' but role belongs to " +
                    $"product '{role.ProductId}'.");
            }
        }
    }

    /// <summary>
    /// Directory Groups and their memberships.
    /// </summary>
    /// <remarks>
    /// The directory owns who is in which group; what this enforces is that a published group
    /// cannot reach outside its own organization. A group whose members came from elsewhere would
    /// make a scope row naming it cross an organization boundary the grant does not cross.
    /// </remarks>
    private static void ValidateDirectoryGroups(
        AccessConfigurationDraft draft,
        IReadOnlySet<string> organizations,
        IReadOnlyDictionary<string, Employee> employees,
        List<string> errors)
    {
        var directoryGroups = draft.DirectoryGroups.ToDictionary(
            group => group.DirectoryGroupId,
            StringComparer.OrdinalIgnoreCase);

        foreach (var group in draft.DirectoryGroups)
        {
            Require(organizations, group.OrganizationId, $"DirectoryGroup({group.DirectoryGroupId})", "organization", errors);
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var member in draft.DirectoryGroupMembers)
        {
            var label = $"DirectoryGroupMember({member.EmployeeId} in {member.DirectoryGroupId})";

            if (!directoryGroups.TryGetValue(member.DirectoryGroupId, out var group))
            {
                errors.Add($"{label}: references directory group '{member.DirectoryGroupId}', which does not exist.");
                continue;
            }

            if (!employees.TryGetValue(member.EmployeeId, out var employee))
            {
                errors.Add($"{label}: references employee '{member.EmployeeId}', which does not exist.");
                continue;
            }

            if (!seen.Add(member.DirectoryGroupId + "" + member.EmployeeId))
            {
                errors.Add($"{label}: duplicate membership.");
            }

            if (!Matches(employee.OrganizationId, group.OrganizationId))
            {
                errors.Add(
                    $"{label}: the employee belongs to organization '{employee.OrganizationId}' but the " +
                    $"directory group belongs to '{group.OrganizationId}'.");
            }
        }
    }

    private static void ValidateScopes(
        AccessConfigurationDraft draft,
        IReadOnlyDictionary<string, GroupRole> grants,
        IReadOnlyDictionary<string, Group> groups,
        IReadOnlyDictionary<string, DirectoryGroup> directoryGroups,
        IReadOnlyDictionary<string, Employee> employees,
        IReadOnlyDictionary<string, Brand> brands,
        List<string> errors)
    {
        foreach (var scope in draft.ScopeAssignments)
        {
            var label = $"ScopeAssignment({scope.ScopeId})";

            if (!grants.TryGetValue(scope.GrantId, out var grant))
            {
                errors.Add($"{label}: references grant '{scope.GrantId}', which does not exist.");
                continue;
            }

            if (!groups.TryGetValue(grant.GroupId, out var group))
            {
                continue;
            }

            if (!ScopeKinds.RequiresValue(scope.Kind))
            {
                if (!string.IsNullOrWhiteSpace(scope.Value))
                {
                    errors.Add($"{label}: kind '{scope.Kind}' takes no value, but '{scope.Value}' was supplied.");
                }

                continue;
            }

            if (string.IsNullOrWhiteSpace(scope.Value))
            {
                errors.Add($"{label}: kind '{scope.Kind}' names a single entity and needs a value.");
                continue;
            }

            // HolderGroup names a relation, not an entity, so there is no organization to check.
            // What has to be true is that the relation is one the engine implements: an
            // unrecognised selector would otherwise be stored and then silently reach nothing.
            if (scope.Kind == ScopeKind.HolderGroup)
            {
                if (!HolderGroupSelectors.IsSupported(scope.Value))
                {
                    errors.Add(
                        $"{label}: kind 'HolderGroup' does not support selector '{scope.Value}'. " +
                        $"Supported: '{HolderGroupSelectors.MyUnits}'.");
                }

                continue;
            }

            // A scope row must point at something inside the grant's own organization. Without
            // this, naming a person or a directory group by identifier would reach across
            // organizations even though the grant does not.
            var targetOrganization = scope.Kind switch
            {
                ScopeKind.Person => employees.TryGetValue(scope.Value, out var employee) ? employee.OrganizationId : null,
                ScopeKind.DirectoryGroup => directoryGroups.TryGetValue(scope.Value, out var directory) ? directory.OrganizationId : null,
                ScopeKind.Brand => brands.TryGetValue(scope.Value, out var brand) ? brand.OrganizationId : null,
                _ => null
            };

            if (targetOrganization is null)
            {
                errors.Add($"{label}: kind '{scope.Kind}' points at '{scope.Value}', which does not exist.");
            }
            else if (!Matches(targetOrganization, group.OrganizationId))
            {
                errors.Add(
                    $"{label}: '{scope.Value}' belongs to organization '{targetOrganization}', but the grant " +
                    $"belongs to organization '{group.OrganizationId}'.");
            }
        }
    }

    private static HashSet<string> Unique(IEnumerable<string> ids, string relation, List<string> errors)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var id in ids)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                errors.Add($"{relation}: an entry has an empty identifier.");
            }
            else if (!seen.Add(id))
            {
                errors.Add($"{relation}: duplicate identifier '{id}'.");
            }
        }

        return seen;
    }

    private static void Require(
        IReadOnlySet<string> known,
        string id,
        string label,
        string what,
        List<string> errors)
    {
        if (!known.Contains(id))
        {
            errors.Add($"{label}: references {what} '{id}', which does not exist.");
        }
    }

    private static bool Matches(string? left, string? right)
        => left is not null && right is not null && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
