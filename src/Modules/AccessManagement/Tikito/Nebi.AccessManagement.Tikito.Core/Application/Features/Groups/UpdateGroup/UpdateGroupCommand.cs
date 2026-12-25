namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Groups.UpdateGroup;

/// <summary>Renames a group. Renaming changes no access.</summary>
public sealed record UpdateGroupCommand(string Name);
