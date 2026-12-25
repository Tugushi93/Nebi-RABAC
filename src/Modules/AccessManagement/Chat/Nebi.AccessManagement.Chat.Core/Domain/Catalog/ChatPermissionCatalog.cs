using Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.AccessManagement.Chat.Core.Domain.Catalog;

/// <summary>
/// The permission keys Chat checks, and what each one is evaluated over.
/// </summary>
/// <remarks>
/// <para>
/// These are Chat own facts. Which key a Chat endpoint demands, and whether that key names a
/// target, are decided by Chat code and nothing else. The shared platform stores the rows and has
/// no opinion about what they mean.
/// </para>
/// <para>
/// Declared here and checked against the live configuration at startup. A key this module
/// believes in that the configuration does not carry is a deployment that would refuse a
/// permission the product own code depends on, which is better found at startup than by the
/// administrator who cannot attach it.
/// </para>
/// </remarks>
public static class ChatPermissionCatalog
{
    public const string MessageRead = "chat.message.read";
    public const string MessageSend = "chat.message.send";

    public static IReadOnlyList<ChatPermissionDefinition> All { get; } =
    [
        new(MessageRead, ScopeDimension.None, EntityStatus.Active),
        new(MessageSend, ScopeDimension.None, EntityStatus.Active)
    ];
}
