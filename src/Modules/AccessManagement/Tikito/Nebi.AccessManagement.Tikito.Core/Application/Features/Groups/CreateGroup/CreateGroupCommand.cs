namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Groups.CreateGroup;

/// <param name="GroupId">
/// Optional. Supplying one makes a deployment reproducible and lets a test assert on a known
/// identifier; omitting it has the module generate a unique one.
/// </param>
public sealed record CreateGroupCommand(string Name, string? GroupId = null);
