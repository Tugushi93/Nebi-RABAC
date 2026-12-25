namespace Nebi.AccessManagement.MockData.Domain.Entities;

/// <summary>
/// The access configuration entities.
/// </summary>
/// <remarks>
/// <para>
/// Every entity is an immutable record. A mutation produces a new instance rather than editing
/// one in place, which is what lets the store publish a whole new configuration atomically and
/// lets a reader hold a snapshot that cannot change underneath it.
/// </para>
/// <para>
/// They are public because the Authorization module reads them through the module's public read
/// contract. They are immutable for the same reason: a reader can hold one and cannot change
/// access configuration with it. The store, the handlers and the validation that guard them are
/// all internal to this module.
/// </para>
/// </remarks>
public enum EntityStatus
{
    Active = 1,
    Disabled = 2
}

/// <summary>
/// The authorization capability a product declares. Matches the proxy's enum by value: the two
/// are separate deployables and must not share a compiled type.
/// </summary>
public enum AuthorizationMode
{
    StandardRbac = 1,
    ScopedRbac = 2
}

/// <summary>The dimension a permission is evaluated over.</summary>
public enum ScopeDimension
{
    None = 0,
    Person = 1,
    Brand = 2
}

/// <summary>How one scope row decides whether a target is in reach.</summary>
public enum ScopeKind
{
    /// <summary>One named employee.</summary>
    Person = 1,

    /// <summary>
    /// Every employee in one named Directory Group.
    /// </summary>
    /// <remarks>
    /// This is the single mechanism behind three of the configured capabilities: an ad-hoc group,
    /// an organizational unit, and an organizational unit including its descendants. The
    /// difference between them is which prepared group the row names, not how the row is
    /// evaluated. Authorization never learns that a hierarchy exists.
    /// </remarks>
    DirectoryGroup = 2,

    /// <summary>Every employee of the organization the assignment belongs to.</summary>
    EveryoneInOrganization = 3,

    /// <summary>The employee record of the caller.</summary>
    Self = 4,

    /// <summary>One named brand.</summary>
    Brand = 5,

    /// <summary>Every brand of the organization the assignment belongs to.</summary>
    AllBrandsOfOrganization = 6
}

/// <summary>
/// What a Directory Group represents, as the directory prepared it.
/// </summary>
/// <remarks>
/// Carried for administrators choosing a group to name in a scope row. Authorization ignores it
/// entirely: all three kinds are evaluated as "is this employee a member", which is what keeps
/// the hierarchy out of the engine.
/// </remarks>
public enum DirectoryGroupKind
{
    /// <summary>A set of people that is not a unit: a project, a committee, a duty roster.</summary>
    Group = 1,

    /// <summary>One organizational unit, its own members only.</summary>
    OrganizationalUnit = 2,

    /// <summary>One organizational unit flattened together with every unit beneath it.</summary>
    OrganizationalUnitWithDescendants = 3
}

public static class ScopeKinds
{
    public static ScopeDimension DimensionOf(ScopeKind kind) => kind switch
    {
        ScopeKind.Person or ScopeKind.DirectoryGroup or ScopeKind.EveryoneInOrganization
            or ScopeKind.Self
            => ScopeDimension.Person,
        ScopeKind.Brand or ScopeKind.AllBrandsOfOrganization
            => ScopeDimension.Brand,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unmapped scope kind.")
    };

    public static bool RequiresValue(ScopeKind kind)
        => kind is ScopeKind.Person or ScopeKind.DirectoryGroup or ScopeKind.Brand;
}

// ---- who ---------------------------------------------------------------------------------------

/// <summary>
/// A platform user.
/// </summary>
/// <remarks>
/// AccessManagement owns a user's <em>access</em>, not their identity. Passwords, MFA and
/// credentials belong to Nebi Identity and are deliberately absent here.
/// </remarks>
public sealed record User(string UserId, string DisplayName, EntityStatus Status);

public sealed record Organization(string OrganizationId, string Name, EntityStatus Status);

/// <summary>
/// Proof that a user belongs to an organization.
/// </summary>
/// <remarks>
/// <para>
/// It carries its own identifier because group membership hangs off it. A user is not put into a
/// group as a bare user; they are put in as a member of the organization that owns the group,
/// which is what makes "the group and the member belong to the same organization" a structural
/// fact rather than a rule somebody has to remember to check.
/// </para>
/// <para>
/// The lifecycle is independent: disabling a membership in one organization leaves every other
/// membership of the same user untouched.
/// </para>
/// </remarks>
public sealed record OrganizationMembership(
    string MembershipId,
    string UserId,
    string OrganizationId,
    EntityStatus Status);

/// <summary>
/// A group of users, scoped to one product and one organization.
/// </summary>
/// <remarks>
/// The context lives on the group rather than on the membership, so a group can never mean one
/// thing in one context and something else in another. It is what keeps a permission granted in
/// one product or organization from leaking into another.
/// </remarks>
public sealed record Group(string GroupId, string Name, string ProductId, string OrganizationId);

/// <summary>
/// One organization membership placed in one group.
/// </summary>
/// <remarks>
/// <para>
/// The reference is to the <see cref="OrganizationMembership"/>, not to the user. A group belongs
/// to one organization, and so does a membership, so the two cannot be joined across the
/// boundary: a cross-organization placement is unrepresentable rather than merely refused.
/// </para>
/// <para>
/// This is the only route by which a user comes to hold anything. There is no user-to-role and no
/// user-to-permission relationship anywhere in this model; an administrator who wants to give one
/// person one permission creates a group of one.
/// </para>
/// </remarks>
public sealed record GroupMembership(string OrganizationMembershipId, string GroupId);

// ---- what --------------------------------------------------------------------------------------

public sealed record Product(string ProductId, string Name, AuthorizationMode AuthorizationMode, EntityStatus Status);

/// <summary>A permission key, owned by exactly one product, with the dimension it is evaluated over.</summary>
public sealed record Permission(
    string PermissionKey,
    string ProductId,
    ScopeDimension TargetDimension,
    EntityStatus Status);

/// <summary>A flat, named list of permission keys, owned by one product.</summary>
/// <summary>Whether a role was provisioned from a product template or built by an administrator.</summary>
public enum RoleType
{
    /// <summary>
    /// Provisioned from a <see cref="RoleTemplate"/> when the product was enabled for the
    /// organization. Its permissions may be customised; the role itself may not be deleted.
    /// </summary>
    Default = 1,

    /// <summary>Created by an administrator. Deletable, subject to the assignment constraint.</summary>
    Custom = 2
}

/// <summary>
/// A role: a named set of permissions of one product, owned by one organization.
/// </summary>
/// <remarks>
/// <para>
/// <paramref name="OrganizationId"/> is the whole of the tenant boundary for roles. Without it a
/// role is shared, and an administrator of one organization editing it changes what another
/// organization's users may do — which is exactly the defect this field exists to close.
/// </para>
/// <para>
/// <paramref name="TemplateRoleId"/> records which <see cref="RoleTemplate"/> a Default role was
/// provisioned from. It is how re-enabling a product finds the existing instance instead of
/// creating a second one, and it is never read when a decision is made.
/// </para>
/// </remarks>
public sealed record Role(
    string RoleId,
    string Name,
    string ProductId,
    string OrganizationId,
    RoleType RoleType = RoleType.Custom,
    string? TemplateRoleId = null);

/// <summary>
/// A product's Default Role catalogue: the template a per-organization role is provisioned from.
/// </summary>
/// <remarks>
/// Platform-owned and global. A template is configuration, not an authorization role: no group
/// may reference one, and the engine never reads one. Editing a template changes what future
/// provisioning produces and leaves every existing organization role alone.
/// </remarks>
public sealed record RoleTemplate(string TemplateRoleId, string ProductId, string Name);

public sealed record RoleTemplatePermission(string TemplateRoleId, string PermissionKey);

/// <summary>
/// Whether one organization may use one product.
/// </summary>
/// <remarks>
/// Both halves must hold for business access: the product must be globally active, and this row
/// must exist and be active. Disabling the row denies authorization immediately and deletes
/// nothing, so re-enabling restores the configuration exactly as it was.
/// </remarks>
public sealed record OrganizationProduct(string OrganizationId, string ProductId, EntityStatus Status);

/// <summary>
/// A user holding platform administrative authority.
/// </summary>
/// <remarks>
/// <para>
/// The one tier above the organization. It is explicit trusted configuration — a row in the
/// store, not a claim, a name match or a caller-supplied flag — and only another platform
/// administrator can write it.
/// </para>
/// <para>
/// It confers <b>administrative</b> authority over every organization. It confers no product
/// business permission whatsoever: the decision engine never reads this table, so a platform
/// administrator reaches HR, CRM or Chat only through an ordinary group of an organization they
/// belong to, like anybody else.
/// </para>
/// </remarks>
public sealed record PlatformAdministrator(string UserId, EntityStatus Status);

public sealed record RolePermission(string RoleId, string PermissionKey);

// ---- the assignment -------------------------------------------------------------------------------

/// <summary>
/// One group holding one role: the central authorization entity.
/// </summary>
/// <remarks>
/// <para>
/// An assignment is the unit that actually grants access, and the unit a decision is made
/// against. It names a group and a role and nothing else: no user, no membership, no permission
/// key and no product. The product is derived from the group and the role, which validation
/// requires to agree.
/// </para>
/// <para>
/// <paramref name="OrganizationId"/> is carried explicitly as the assignment's own boundary, and
/// must equal both the group's and the role's. Three fields that must agree is more than the
/// minimum needed to store the fact; it is the point. The assignment is what scope rows hang off
/// and what <c>via</c> reports, so it states its own tenant rather than inheriting one.
/// </para>
/// <para>
/// Scope rows reference the assignment, so the same role handed to two groups can reach two
/// different sets of people.
/// </para>
/// </remarks>
public sealed record Assignment(
    string AssignmentId,
    string OrganizationId,
    string GroupId,
    string RoleId);

/// <summary>One scope row of one assignment. Scoped RBAC products only.</summary>
/// <remarks>
/// Which kinds a row may carry is not decided here. It is whatever the product's registered
/// integration declares, so adding a second scope-bearing product needs no change to this type.
/// </remarks>
public sealed record AssignmentScope(
    string AssignmentScopeId,
    string AssignmentId,
    ScopeKind Kind,
    string? Value);

// ---- what scope is evaluated against -------------------------------------------------------------

/// <summary>
/// One organizational unit, as HR reference data.
/// </summary>
/// <remarks>
/// Reference data only. Scope is never expressed against a department: the directory projects
/// units into <see cref="DirectoryGroup"/> rows, and scope names those. Nothing in authorization
/// reads this entity.
/// </remarks>
public sealed record Department(string DepartmentId, string OrganizationId, string Name);

/// <summary>
/// A prepared set of employees, as the directory publishes it.
/// </summary>
/// <remarks>
/// <para>
/// This is how organizational structure reaches authorization. The directory owns the hierarchy
/// and flattens it: a unit becomes one group of its own members, and the same unit "including
/// everyone beneath it" becomes a second group whose membership the directory has already
/// expanded. Both arrive here as plain membership lists.
/// </para>
/// <para>
/// That division is the point. Authorization answers one question — is this employee a member of
/// this group — and therefore never walks a tree, never caches one, and cannot disagree with the
/// directory about what the tree looks like. Re-parenting a unit is a directory change that
/// republishes memberships; no scope row is touched.
/// </para>
/// <para>
/// For this phase the directory is simulated: these rows are seeded rather than pushed in by a
/// directory service.
/// </para>
/// </remarks>
public sealed record DirectoryGroup(
    string DirectoryGroupId,
    string OrganizationId,
    string Name,
    DirectoryGroupKind Kind);

/// <summary>One employee's membership of one Directory Group.</summary>
public sealed record DirectoryGroupMember(string DirectoryGroupId, string EmployeeId);

/// <summary>
/// An HR employee: the Person target of a scope-bearing permission.
/// </summary>
/// <remarks>
/// <paramref name="UserId"/> links the employee record to a platform user. It is optional because
/// not every employee has an account, and it is what <see cref="ScopeKind.Self"/> resolves
/// through.
/// </remarks>
public sealed record Employee(
    string EmployeeId,
    string OrganizationId,
    string DepartmentId,
    string DisplayName,
    string? UserId);

/// <summary>
/// A brand of one organization: the Brand target of a scope-bearing permission.
/// </summary>
/// <remarks>
/// <para>
/// The platform owns a brand's existence and its status. A disabled brand is a target nothing
/// reaches, through any product and any scope row, until it is enabled again.
/// </para>
/// <para>
/// Which products of the organization the brand is available in is a separate fact, held as
/// <see cref="OrganizationProductBrand"/> rows, so a brand can be live in one product and
/// switched off in another without touching the brand itself.
/// </para>
/// </remarks>
public sealed record Brand(string BrandId, string OrganizationId, string Name, EntityStatus Status = EntityStatus.Active);

/// <summary>
/// Whether one brand of an organization is available in one of the organization's products.
/// </summary>
/// <remarks>
/// Authorization requires the brand to be active, this row to exist and be active, and the
/// organization's subscription to the product to be active. Disabling the row denies at once;
/// explicit Brand scope rows naming the brand in that product are revoked with it and are not
/// restored by re-enabling, so an administrator reassigns them deliberately.
/// </remarks>
public sealed record OrganizationProductBrand(
    string OrganizationId,
    string ProductId,
    string BrandId,
    EntityStatus Status);

// ---- audit ------------------------------------------------------------------------------------------

/// <summary>
/// One administrative change to access configuration.
/// </summary>
/// <remarks>
/// Written in the same commit as the change it records, so the two cannot diverge. This is the
/// administrative change history and is deliberately separate from authorization decision
/// telemetry, which is high volume and has a different audience and retention.
/// </remarks>
public sealed record AuditRecord(
    string AuditId,
    string ActorId,
    string? ProductId,
    string? OrganizationId,
    string Action,
    string EntityType,
    string EntityId,
    DateTimeOffset TimestampUtc,
    string? CorrelationId,
    string? PreviousValue,
    string? NewValue);
