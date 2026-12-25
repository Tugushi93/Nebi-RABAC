using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Chat.Core.Domain;
using Nebi.AccessManagement.Chat.Core.Domain.Catalog;
using Nebi.AccessManagement.MockData.Domain.Entities;
using static Nebi.AccessManagement.Chat.Core.Domain.Catalog.ChatPermissionCatalog;

namespace Nebi.AccessManagement.Chat.Infrastructure.Seed;

/// <summary>
/// Everything in the development seed that belongs to Chat.
/// </summary>
/// <remarks>
/// Chat is enabled for org-a only, and no HR user is in it. A second Standard RBAC product with
/// its own population is what makes product isolation demonstrable rather than merely asserted.
/// </remarks>
public static class ChatSeedData
{
    public const string ProductId = ChatProduct.Id;

    public static IReadOnlyList<Product> Products =>
    [
        new Product(ProductId, "Nebi Chat", AuthorizationMode.StandardRbac, EntityStatus.Active)
    ];

    public static IReadOnlyList<Permission> Permissions =>
    [
        new Permission(MessageRead, ProductId, ScopeDimension.None, EntityStatus.Active),
        new Permission(MessageSend, ProductId, ScopeDimension.None, EntityStatus.Active)
    ];

    public static IReadOnlyList<RoleTemplate> RoleTemplates =>
    [
        new RoleTemplate(ChatDefaultRoleTemplates.Participant, ProductId, "Chat Participant")
    ];

    public static IReadOnlyList<RoleTemplatePermission> RoleTemplatePermissions =>
    [
        new RoleTemplatePermission(ChatDefaultRoleTemplates.Participant, MessageRead),
        new RoleTemplatePermission(ChatDefaultRoleTemplates.Participant, MessageSend)
    ];

    // Deliberately org-a only: a product one organization has and another does not is the case
    // the whole OrganizationProduct relationship exists for.
    public static IReadOnlyList<OrganizationProduct> OrganizationProducts =>
    [
        new OrganizationProduct("org-a", ProductId, EntityStatus.Active)
    ];

    public static IReadOnlyList<Role> Roles =>
    [
        new Role("role-a-chat-participant", "Chat Participant", ProductId, "org-a", RoleType.Default, ChatDefaultRoleTemplates.Participant)
    ];

    public static IReadOnlyList<RolePermission> RolePermissions =>
    [
        new RolePermission("role-a-chat-participant", MessageRead),
        new RolePermission("role-a-chat-participant", MessageSend)
    ];

    public static IReadOnlyList<Group> Groups =>
    [
        new Group("grp-a-chat-users", "Chat Users (A)", ProductId, "org-a")
    ];

    public static IReadOnlyList<GroupMembership> GroupMemberships =>
    [
        new GroupMembership("mem-levan-a", "grp-a-chat-users")
    ];

    public static IReadOnlyList<Assignment> Assignments =>
    [
        new Assignment("assignment-a-chat", "org-a", "grp-a-chat-users", "role-a-chat-participant")
    ];

    /// <summary>The Chat rows as one partial table set, for the composition root to hand to the platform.</summary>
    public static AccessConfigurationTables Tables => new()
    {
        Products = ChatSeedData.Products,
        Permissions = ChatSeedData.Permissions,
        RoleTemplates = ChatSeedData.RoleTemplates,
        RoleTemplatePermissions = ChatSeedData.RoleTemplatePermissions,
        OrganizationProducts = ChatSeedData.OrganizationProducts,
        Roles = ChatSeedData.Roles,
        RolePermissions = ChatSeedData.RolePermissions,
        Groups = ChatSeedData.Groups,
        GroupMemberships = ChatSeedData.GroupMemberships,
        Assignments = ChatSeedData.Assignments,
    };
}
