namespace Nebi.AccessManagement.Chat.Core.Application.Features.Users;

/// <summary>A user who reaches Chat in this organization, and the groups that put them there.</summary>
public sealed record ProductUserResponse(
    string UserId,
    string DisplayName,
    string Status,
    IReadOnlyList<string> GroupIds);
