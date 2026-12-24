namespace Nebi.AccessManagement.Chat.Core.Domain;

/// <summary>The Chat product identifier.</summary>
/// <remarks>
/// The one place the string lives. Nothing in the shared platform names it: a deployment without
/// Chat drops this assembly and the line that registers it, and the platform does not notice.
/// </remarks>
public static class ChatProduct
{
    public const string Id = "chat";
}
