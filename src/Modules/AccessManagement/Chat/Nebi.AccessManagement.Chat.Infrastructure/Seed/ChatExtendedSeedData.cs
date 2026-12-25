using Nebi.AccessManagement.Chat.Core.Domain.Catalog;
using Nebi.AccessManagement.MockData.Development;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using static Nebi.AccessManagement.Chat.Core.Domain.Catalog.ChatPermissionCatalog;
using static Nebi.AccessManagement.MockData.Development.ExtendedDirectory;

namespace Nebi.AccessManagement.Chat.Infrastructure.Seed;

/// <summary>
/// Chat's part of the <see cref="SeedProfile.Extended"/> dataset: subscriptions for Nebi Armenia,
/// Nebi Azerbaijan and Nebi Turkey (org-b still has none — a missing subscription, not a disabled
/// one), a Default Chat Participant per organization, and three organization-local custom roles.
/// Chat's catalogue has two keys, so "Chat Moderator" is read and send together: the catalogue
/// offers nothing stronger, and the role does not pretend otherwise.
/// </summary>
public static class ChatExtendedSeedData
{
    public const string ProductId = ChatSeedData.ProductId;

    private const string A = OrgA;
    private const string AM = OrgArmenia;
    private const string AZ = OrgAzerbaijan;
    private const string TR = OrgTurkey;

    private static string Suffix(string organizationId) => organizationId["org-".Length..];

    private static string RoleId(string organizationId, string slug) => $"role-{Suffix(organizationId)}-chat-{slug}";

    public static IReadOnlyList<OrganizationProduct> OrganizationProducts =>
    [
        new OrganizationProduct(AM, ProductId, EntityStatus.Active),
        new OrganizationProduct(AZ, ProductId, EntityStatus.Active),
        new OrganizationProduct(TR, ProductId, EntityStatus.Active)
    ];

    private static readonly string[] CustomRoleOrganizations = [A, AM, AZ, TR];

    private static readonly (string Slug, string Name, string[] Keys)[] CustomRoles =
    [
        ("read-only", "Read-only Chat User", [MessageRead]),
        ("sender", "Message Sender", [MessageSend]),
        ("moderator", "Chat Moderator", [MessageRead, MessageSend])
    ];

    public static IReadOnlyList<Role> Roles =>
    [
        .. new[] { AM, AZ, TR }.Select(org => new Role(RoleId(org, "participant"), "Chat Participant", ProductId, org, RoleType.Default, ChatDefaultRoleTemplates.Participant)),
        .. CustomRoleOrganizations.SelectMany(org => CustomRoles.Select(role => new Role(RoleId(org, role.Slug), role.Name, ProductId, org)))
    ];

    public static IReadOnlyList<RolePermission> RolePermissions =>
    [
        .. new[] { AM, AZ, TR }.SelectMany(org => ChatSeedData.RoleTemplatePermissions.Select(link => new RolePermission(RoleId(org, "participant"), link.PermissionKey))),
        .. CustomRoleOrganizations.SelectMany(org => CustomRoles.SelectMany(role => role.Keys.Select(key => new RolePermission(RoleId(org, role.Slug), key))))
    ];

    private sealed record Grant(string GroupId, string GroupName, string OrganizationId, string[] Members, (string RoleId, string AssignmentId)[] Assignments);

    private static IReadOnlyList<Grant> Grants =>
    [
        new("grp-a-chat-moderators", "Chat Moderators (A)", A, [ChatModeratorA], [(RoleId(A, "moderator"), "assignment-a-chat-moderators")]),
        new("grp-a-chat-readers", "Chat Readers (A)", A, [ChatReadOnlyA, .. ActiveStaffOf(A).Skip(33).Take(5)], [(RoleId(A, "read-only"), "assignment-a-chat-readers")]),
        new("grp-a-chat-senders", "Chat Senders (A)", A, [ScenarioA, .. ActiveStaffOf(A).Skip(38).Take(4)], [(RoleId(A, "sender"), "assignment-a-chat-senders")]),
        new("grp-a-chat-staff", "Chat Staff (A)", A, [.. ActiveStaffOf(A).Skip(2).Take(10)], [("role-a-chat-participant", "assignment-a-chat-staff")]),

        new("grp-am-chat-moderators", "Chat Moderators (AM)", AM, [ChatModeratorArmenia], [(RoleId(AM, "moderator"), "assignment-am-chat-moderators")]),
        new("grp-am-chat-senders", "Chat Senders (AM)", AM, [ChatSenderArmenia, .. ActiveStaffOf(AM).Skip(13).Take(4)], [(RoleId(AM, "sender"), "assignment-am-chat-senders")]),
        new("grp-am-chat-readers", "Chat Readers (AM)", AM, [ChatReadOnlyArmenia, .. ActiveStaffOf(AM).Skip(17).Take(3)], [(RoleId(AM, "read-only"), "assignment-am-chat-readers")]),
        new("grp-am-chat-participants", "Chat Participants (AM)", AM, [HrAdministratorArmenia, HrFinanceManagerArmenia], [(RoleId(AM, "participant"), "assignment-am-chat-participants")]),

        new("grp-az-chat-senders", "Chat Senders (AZ)", AZ, [ChatSenderAzerbaijan], [(RoleId(AZ, "sender"), "assignment-az-chat-senders")]),
        new("grp-az-chat-participants", "Chat Participants (AZ)", AZ, [.. ActiveStaffOf(AZ).Skip(12).Take(8)], [(RoleId(AZ, "participant"), "assignment-az-chat-participants")]),

        new("grp-tr-chat-moderators", "Chat Moderators (TR)", TR, [ChatModeratorTurkey], [(RoleId(TR, "moderator"), "assignment-tr-chat-moderators"), (RoleId(TR, "participant"), "assignment-tr-chat-moderators-participant")]),
        new("grp-tr-chat-participants", "Chat Participants (TR)", TR, [.. ActiveStaffOf(TR).Take(12)], [(RoleId(TR, "participant"), "assignment-tr-chat-participants")])
    ];

    public static IReadOnlyList<Group> Groups => [.. Grants.Select(grant => new Group(grant.GroupId, grant.GroupName, ProductId, grant.OrganizationId))];

    public static IReadOnlyList<GroupMembership> GroupMemberships =>
        [.. Grants.SelectMany(grant => grant.Members.Select(user => new GroupMembership(MembershipId(user, grant.OrganizationId), grant.GroupId)))];

    public static IReadOnlyList<Assignment> Assignments =>
        [.. Grants.SelectMany(grant => grant.Assignments.Select(a => new Assignment(a.AssignmentId, grant.OrganizationId, grant.GroupId, a.RoleId)))];

    public static AccessConfigurationTables Tables => new()
    {
        OrganizationProducts = OrganizationProducts,
        Roles = Roles,
        RolePermissions = RolePermissions,
        Groups = Groups,
        GroupMemberships = GroupMemberships,
        Assignments = Assignments
    };
}
