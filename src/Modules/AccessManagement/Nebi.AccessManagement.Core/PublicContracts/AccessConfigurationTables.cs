using Nebi.AccessManagement.Core.Domain.Entities;

namespace Nebi.AccessManagement.Core.PublicContracts;

/// <summary>
/// One complete, immutable set of access configuration tables.
/// </summary>
/// <remarks>
/// This is the unit the store publishes. A commit builds a whole new instance and swaps it in
/// with a single reference assignment, which is what makes an administrative change atomic from
/// a reader's point of view: there is no moment at which half the relationships are updated.
/// </remarks>
public sealed record AccessConfigurationTables
{
    public long Revision { get; init; }

    public IReadOnlyList<User> Users { get; init; } = [];

    public IReadOnlyList<Organization> Organizations { get; init; } = [];

    public IReadOnlyList<OrganizationMembership> OrganizationMemberships { get; init; } = [];

    public IReadOnlyList<Product> Products { get; init; } = [];

    public IReadOnlyList<Group> Groups { get; init; } = [];

    public IReadOnlyList<UserGroup> UserGroups { get; init; } = [];

    public IReadOnlyList<Role> Roles { get; init; } = [];

    public IReadOnlyList<GroupRole> GroupRoles { get; init; } = [];

    public IReadOnlyList<Permission> Permissions { get; init; } = [];

    public IReadOnlyList<RolePermission> RolePermissions { get; init; } = [];

    public IReadOnlyList<ScopeAssignment> ScopeAssignments { get; init; } = [];

    public IReadOnlyList<Department> Departments { get; init; } = [];

    /// <summary>Prepared employee sets published by the directory. See <see cref="DirectoryGroup"/>.</summary>
    public IReadOnlyList<DirectoryGroup> DirectoryGroups { get; init; } = [];

    public IReadOnlyList<DirectoryGroupMember> DirectoryGroupMembers { get; init; } = [];

    public IReadOnlyList<Employee> Employees { get; init; } = [];

    public IReadOnlyList<Brand> Brands { get; init; } = [];

    /// <summary>Administrative change history, committed with the change it records.</summary>
    public IReadOnlyList<AuditRecord> AuditRecords { get; init; } = [];
}
