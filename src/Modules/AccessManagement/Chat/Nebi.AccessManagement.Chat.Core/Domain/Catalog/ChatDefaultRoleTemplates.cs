using static Nebi.AccessManagement.Chat.Core.Domain.Catalog.ChatPermissionCatalog;

namespace Nebi.AccessManagement.Chat.Core.Domain.Catalog;

/// <summary>
/// The roles Chat ships with, provisioned into an organization when the product is enabled for it.
/// </summary>
/// <remarks>
/// A template is what a Default role is created from, not an authorization role: no group holds
/// one and the decision engine never reads one. An organization may customise the permissions of
/// the role it was given without touching the template or any other organization copy.
/// </remarks>
public static class ChatDefaultRoleTemplates
{
    public const string Participant = "tmpl-chat-participant";

    public static IReadOnlyList<ChatRoleTemplateDefinition> All { get; } =
    [
        new(
            Participant,
            "Chat Participant",
            [
                MessageRead,
                MessageSend
            ])
    ];
}
