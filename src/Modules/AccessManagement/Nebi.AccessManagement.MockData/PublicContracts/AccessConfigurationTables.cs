using Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.AccessManagement.MockData.PublicContracts;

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

    public IReadOnlyList<GroupMembership> GroupMemberships { get; init; } = [];

    public IReadOnlyList<Role> Roles { get; init; } = [];

    public IReadOnlyList<Assignment> Assignments { get; init; } = [];

    public IReadOnlyList<Permission> Permissions { get; init; } = [];

    public IReadOnlyList<RolePermission> RolePermissions { get; init; } = [];

    /// <summary>Which organization may use which product. Written only by a platform administrator.</summary>
    public IReadOnlyList<OrganizationProduct> OrganizationProducts { get; init; } = [];

    /// <summary>The global Default Role catalogue, per product. Never read when a decision is made.</summary>
    public IReadOnlyList<RoleTemplate> RoleTemplates { get; init; } = [];

    public IReadOnlyList<RoleTemplatePermission> RoleTemplatePermissions { get; init; } = [];

    /// <summary>The platform administrative tier. Explicit configuration, not a claim.</summary>
    public IReadOnlyList<PlatformAdministrator> PlatformAdministrators { get; init; } = [];

    public IReadOnlyList<AssignmentScope> AssignmentScopes { get; init; } = [];

    public IReadOnlyList<Department> Departments { get; init; } = [];

    /// <summary>Prepared employee sets published by the directory. See <see cref="DirectoryGroup"/>.</summary>
    public IReadOnlyList<DirectoryGroup> DirectoryGroups { get; init; } = [];

    public IReadOnlyList<DirectoryGroupMember> DirectoryGroupMembers { get; init; } = [];

    public IReadOnlyList<Employee> Employees { get; init; } = [];

    public IReadOnlyList<Brand> Brands { get; init; } = [];

    public IReadOnlyList<OrganizationProductBrand> OrganizationProductBrands { get; init; } = [];

    /// <summary>Administrative change history, committed with the change it records.</summary>
    public IReadOnlyList<AuditRecord> AuditRecords { get; init; } = [];
}
