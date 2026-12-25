using Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.AccessManagement.MockData.Domain.Services;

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
        var assignments = draft.Assignments.ToDictionary(assignment => assignment.AssignmentId, StringComparer.OrdinalIgnoreCase);
        var departments = draft.Departments.ToDictionary(d => d.DepartmentId, StringComparer.OrdinalIgnoreCase);
        var employees = draft.Employees.ToDictionary(e => e.EmployeeId, StringComparer.OrdinalIgnoreCase);
        var brands = draft.Brands.ToDictionary(brand => brand.BrandId, StringComparer.OrdinalIgnoreCase);
        var directoryGroups = draft.DirectoryGroups.ToDictionary(g => g.DirectoryGroupId, StringComparer.OrdinalIgnoreCase);

        Unique(draft.Groups.Select(group => group.GroupId), "Group", errors);
        Unique(draft.Roles.Select(role => role.RoleId), "Role", errors);
        Unique(draft.Assignments.Select(assignment => assignment.AssignmentId), "Assignment", errors);
        Unique(draft.Permissions.Select(p => p.PermissionKey), "Permission", errors);
        Unique(draft.AssignmentScopes.Select(scope => scope.AssignmentScopeId), "AssignmentScope", errors);
        Unique(draft.DirectoryGroups.Select(group => group.DirectoryGroupId), "DirectoryGroup", errors);

        // A membership carries its own identifier because group membership references it, and a
        // user has at most one membership per organization — two would make "this user's
        // membership of org-a" ambiguous for every group they are in.
        Unique(
            draft.OrganizationMemberships.Select(membership => membership.MembershipId),
            "OrganizationMembership",
            errors);

        var membershipsById = new Dictionary<string, OrganizationMembership>(StringComparer.OrdinalIgnoreCase);
        var membershipPairs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var membership in draft.OrganizationMemberships)
        {
            var label = $"OrganizationMembership({membership.MembershipId})";

            Require(users, membership.UserId, label, "user", errors);
            Require(organizations, membership.OrganizationId, label, "organization", errors);

            membershipsById[membership.MembershipId] = membership;

            if (!membershipPairs.Add(membership.UserId + "" + membership.OrganizationId))
            {
                errors.Add(
                    $"{label}: user '{membership.UserId}' already has a membership of organization " +
                    $"'{membership.OrganizationId}'.");
            }
        }

        // One display name per product and organization. Enforced here as well as in the use
        // cases so that it holds for the published configuration however the change arrived: the
        // commit is what makes it atomic, and a check that only ran before the write could be
        // overtaken by another commit between the two.
        var groupNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var group in draft.Groups)
        {
            Require(products, group.ProductId, $"Group({group.GroupId})", "product", errors);
            Require(organizations, group.OrganizationId, $"Group({group.GroupId})", "organization", errors);

            if (DisplayNames.IsBlank(group.Name))
            {
                errors.Add($"Group({group.GroupId}): a group needs a name.");
                continue;
            }

            if (!groupNames.Add($"{group.OrganizationId}{group.ProductId}{DisplayNames.Normalize(group.Name)}"))
            {
                errors.Add(
                    $"Group({group.GroupId}): organization '{group.OrganizationId}' already has a group named " +
                    $"'{group.Name}' in product '{group.ProductId}'.");
            }
        }

        foreach (var role in draft.Roles)
        {
            Require(products, role.ProductId, $"Role({role.RoleId})", "product", errors);
            Require(organizations, role.OrganizationId, $"Role({role.RoleId})", "organization", errors);

            // A Default role must name the template it came from, and that template must belong
            // to the same product. Provisioning finds an existing instance by this link, so a
            // broken one would silently produce a second copy on the next activation.
            if (role.RoleType == RoleType.Default && string.IsNullOrWhiteSpace(role.TemplateRoleId))
            {
                errors.Add($"Role({role.RoleId}): a Default role must name the template it was provisioned from.");
            }
        }

        var roleTemplates = draft.RoleTemplates.ToDictionary(t => t.TemplateRoleId, StringComparer.OrdinalIgnoreCase);
        Unique(draft.RoleTemplates.Select(template => template.TemplateRoleId), "RoleTemplate", errors);

        foreach (var role in draft.Roles.Where(role => role.TemplateRoleId is not null))
        {
            if (!roleTemplates.TryGetValue(role.TemplateRoleId!, out var template))
            {
                errors.Add($"Role({role.RoleId}): references template '{role.TemplateRoleId}', which does not exist.");
            }
            else if (!Matches(template.ProductId, role.ProductId))
            {
                errors.Add(
                    $"Role({role.RoleId}): template '{role.TemplateRoleId}' belongs to product " +
                    $"'{template.ProductId}' but the role belongs to '{role.ProductId}'.");
            }
        }

        // One Default role per template per organization. Two would mean one of them is
        // unreachable configuration nobody is maintaining.
        var provisioned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var role in draft.Roles.Where(role => role.RoleType == RoleType.Default && role.TemplateRoleId is not null))
        {
            if (!provisioned.Add(role.TemplateRoleId + "" + role.OrganizationId))
            {
                errors.Add(
                    $"Role({role.RoleId}): organization '{role.OrganizationId}' already has a Default role " +
                    $"provisioned from template '{role.TemplateRoleId}'.");
            }
        }

        ValidateRoleTemplatePermissions(draft, roleTemplates, permissions, errors);
        ValidateOrganizationProducts(draft, organizations, products, errors);
        ValidateBrands(draft, organizations, products, brands, errors);

        foreach (var administrator in draft.PlatformAdministrators)
        {
            Require(users, administrator.UserId, $"PlatformAdministrator({administrator.UserId})", "user", errors);
        }

        Unique(draft.PlatformAdministrators.Select(a => a.UserId), "PlatformAdministrator", errors);

        foreach (var permission in draft.Permissions)
        {
            Require(products, permission.ProductId, $"Permission({permission.PermissionKey})", "product", errors);
        }

        ValidateGroupMemberships(draft, membershipsById, groups, errors);
        ValidateRolePermissions(draft, roles, permissions, errors);
        ValidateAssignments(draft, groups, roles, organizations, errors);
        ValidateDirectoryGroups(draft, organizations, employees, errors);
        ValidateScopes(draft, assignments, groups, directoryGroups, employees, brands, errors);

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

    /// <summary>
    /// Group membership: one organization membership placed in one group.
    /// </summary>
    /// <remarks>
    /// The organization check is the important one. A group grants access inside its
    /// organization, so joining it to a membership of a different organization would hand
    /// somebody access across a boundary nothing else in the system would stop. Because the link
    /// is to the membership rather than to the user, the two organizations are both present and
    /// the comparison is direct.
    /// </remarks>
    private static void ValidateGroupMemberships(
        AccessConfigurationDraft draft,
        IReadOnlyDictionary<string, OrganizationMembership> memberships,
        IReadOnlyDictionary<string, Group> groups,
        List<string> errors)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var link in draft.GroupMemberships)
        {
            var label = $"GroupMembership({link.OrganizationMembershipId} in {link.GroupId})";

            if (!memberships.TryGetValue(link.OrganizationMembershipId, out var membership))
            {
                errors.Add(
                    $"{label}: references organization membership '{link.OrganizationMembershipId}', " +
                    "which does not exist.");
                continue;
            }

            if (!groups.TryGetValue(link.GroupId, out var group))
            {
                errors.Add($"{label}: references group '{link.GroupId}', which does not exist.");
                continue;
            }

            if (!seen.Add(link.OrganizationMembershipId + "␟" + link.GroupId))
            {
                errors.Add($"{label}: duplicate membership.");
            }

            if (!Matches(membership.OrganizationId, group.OrganizationId))
            {
                errors.Add(
                    $"{label}: the membership belongs to organization '{membership.OrganizationId}' but the " +
                    $"group belongs to organization '{group.OrganizationId}'.");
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

    /// <summary>
    /// Assignments: the central entity, and the one place these invariants cannot be forgotten.
    /// </summary>
    /// <remarks>
    /// An assignment is what actually gives access, so all three organizations — its own, its
    /// group's and its role's — must agree, and so must the group's and role's products. The
    /// handlers check the same things and return a better message; this is the check that holds
    /// for the published configuration however the change arrived.
    /// </remarks>
    private static void ValidateAssignments(
        AccessConfigurationDraft draft,
        IReadOnlyDictionary<string, Group> groups,
        IReadOnlyDictionary<string, Role> roles,
        IReadOnlySet<string> organizations,
        List<string> errors)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var assignment in draft.Assignments)
        {
            var label = $"Assignment({assignment.AssignmentId})";

            Require(organizations, assignment.OrganizationId, label, "organization", errors);

            if (!groups.TryGetValue(assignment.GroupId, out var group))
            {
                errors.Add($"{label}: references group '{assignment.GroupId}', which does not exist.");
                continue;
            }

            if (!roles.TryGetValue(assignment.RoleId, out var role))
            {
                errors.Add($"{label}: references role '{assignment.RoleId}', which does not exist.");
                continue;
            }

            if (!seen.Add(assignment.GroupId + "␟" + assignment.RoleId))
            {
                errors.Add(
                    $"{label}: role '{assignment.RoleId}' is already assigned to group '{assignment.GroupId}'.");
            }

            // Product isolation, at the point where access is actually granted.
            if (!Matches(group.ProductId, role.ProductId))
            {
                errors.Add(
                    $"{label}: group belongs to product '{group.ProductId}' but role belongs to " +
                    $"product '{role.ProductId}'.");
            }

            // Organization isolation, at the same point and for the same reason.
            if (!Matches(group.OrganizationId, role.OrganizationId))
            {
                errors.Add(
                    $"{label}: group belongs to organization '{group.OrganizationId}' but role belongs to " +
                    $"organization '{role.OrganizationId}'.");
            }

            if (!Matches(assignment.OrganizationId, group.OrganizationId))
            {
                errors.Add(
                    $"{label}: the assignment belongs to organization '{assignment.OrganizationId}' but its " +
                    $"group belongs to organization '{group.OrganizationId}'.");
            }
        }
    }

    /// <summary>
    /// Template permission sets: same product-isolation rule as a real role, and no duplicates.
    /// </summary>
    /// <remarks>
    /// A template is never evaluated, but it is copied into roles that are. An invalid template
    /// would produce invalid roles on the next product activation, which is a worse failure
    /// because it happens long after the mistake was made.
    /// </remarks>
    private static void ValidateRoleTemplatePermissions(
        AccessConfigurationDraft draft,
        IReadOnlyDictionary<string, RoleTemplate> templates,
        IReadOnlyDictionary<string, Permission> permissions,
        List<string> errors)
    {
        foreach (var template in draft.RoleTemplates)
        {
            Require(
                new HashSet<string>(draft.Products.Select(product => product.ProductId), StringComparer.OrdinalIgnoreCase),
                template.ProductId,
                $"RoleTemplate({template.TemplateRoleId})",
                "product",
                errors);
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var link in draft.RoleTemplatePermissions)
        {
            var label = $"RoleTemplatePermission({link.TemplateRoleId} -> {link.PermissionKey})";

            if (!templates.TryGetValue(link.TemplateRoleId, out var template))
            {
                errors.Add($"{label}: references template '{link.TemplateRoleId}', which does not exist.");
                continue;
            }

            if (!permissions.TryGetValue(link.PermissionKey, out var permission))
            {
                errors.Add($"{label}: references permission '{link.PermissionKey}', which does not exist.");
                continue;
            }

            if (!seen.Add(link.TemplateRoleId + "" + link.PermissionKey))
            {
                errors.Add($"{label}: duplicate assignment.");
            }

            if (!Matches(template.ProductId, permission.ProductId))
            {
                errors.Add(
                    $"{label}: template belongs to product '{template.ProductId}' but permission belongs to " +
                    $"product '{permission.ProductId}'.");
            }
        }
    }

    /// <summary>Which organization may use which product: both ends must exist, once each.</summary>
    /// <summary>
    /// Brands and their availability per product.
    /// </summary>
    /// <remarks>
    /// A brand belongs to one organization, and an availability row joins it to a product of
    /// that same organization. A row naming another organization's brand would let a Brand scope
    /// reach across the boundary the assignment does not cross.
    /// </remarks>
    private static void ValidateBrands(
        AccessConfigurationDraft draft,
        IReadOnlySet<string> organizations,
        IReadOnlySet<string> products,
        IReadOnlyDictionary<string, Brand> brands,
        List<string> errors)
    {
        Unique(draft.Brands.Select(brand => brand.BrandId), "Brand", errors);

        foreach (var brand in draft.Brands)
        {
            Require(organizations, brand.OrganizationId, $"Brand({brand.BrandId})", "organization", errors);

            if (string.IsNullOrWhiteSpace(brand.Name))
            {
                errors.Add($"Brand({brand.BrandId}): a brand needs a name.");
            }
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var link in draft.OrganizationProductBrands)
        {
            var label = $"OrganizationProductBrand({link.OrganizationId} -> {link.ProductId} -> {link.BrandId})";

            Require(organizations, link.OrganizationId, label, "organization", errors);
            Require(products, link.ProductId, label, "product", errors);

            if (!brands.TryGetValue(link.BrandId, out var brand))
            {
                errors.Add($"{label}: references brand '{link.BrandId}', which does not exist.");
            }
            else if (!Matches(brand.OrganizationId, link.OrganizationId))
            {
                errors.Add(
                    $"{label}: brand '{link.BrandId}' belongs to organization '{brand.OrganizationId}', " +
                    $"not '{link.OrganizationId}'.");
            }

            if (!seen.Add(link.OrganizationId + "" + link.ProductId + "" + link.BrandId))
            {
                errors.Add($"{label}: duplicate assignment.");
            }
        }
    }

    private static void ValidateOrganizationProducts(
        AccessConfigurationDraft draft,
        IReadOnlySet<string> organizations,
        IReadOnlySet<string> products,
        List<string> errors)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var link in draft.OrganizationProducts)
        {
            var label = $"OrganizationProduct({link.OrganizationId} -> {link.ProductId})";

            Require(organizations, link.OrganizationId, label, "organization", errors);
            Require(products, link.ProductId, label, "product", errors);

            if (!seen.Add(link.OrganizationId + "" + link.ProductId))
            {
                errors.Add($"{label}: duplicate assignment.");
            }
        }
    }

    /// <summary>
    /// Directory Groups and their memberships.
    /// </summary>
    /// <remarks>
    /// The directory owns who is in which group; what this enforces is that a published group
    /// cannot reach outside its own organization. A group whose members came from elsewhere would
    /// make a scope row naming it cross an organization boundary the assignment does not cross.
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
        IReadOnlyDictionary<string, Assignment> assignments,
        IReadOnlyDictionary<string, Group> groups,
        IReadOnlyDictionary<string, DirectoryGroup> directoryGroups,
        IReadOnlyDictionary<string, Employee> employees,
        IReadOnlyDictionary<string, Brand> brands,
        List<string> errors)
    {
        foreach (var scope in draft.AssignmentScopes)
        {
            var label = $"AssignmentScope({scope.AssignmentScopeId})";

            if (!assignments.TryGetValue(scope.AssignmentId, out var assignment))
            {
                errors.Add($"{label}: references assignment '{scope.AssignmentId}', which does not exist.");
                continue;
            }

            if (!groups.TryGetValue(assignment.GroupId, out var group))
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

            // A scope row must point at something inside the assignment's own organization. Without
            // this, naming a person or a directory group by identifier would reach across
            // organizations even though the assignment does not.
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
                    $"{label}: '{scope.Value}' belongs to organization '{targetOrganization}', but the assignment " +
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
