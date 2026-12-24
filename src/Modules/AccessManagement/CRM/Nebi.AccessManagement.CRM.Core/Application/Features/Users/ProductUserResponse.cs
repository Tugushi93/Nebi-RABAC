namespace Nebi.AccessManagement.CRM.Core.Application.Features.Users;

/// <summary>A user who reaches CRM in this organization, and the groups that put them there.</summary>
public sealed record ProductUserResponse(
    string UserId,
    string DisplayName,
    string Status,
    IReadOnlyList<string> GroupIds);
