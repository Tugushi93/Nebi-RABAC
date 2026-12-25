namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Groups.CreateGroup;

/// <summary>What has to be true of the input before anything is looked up.</summary>
/// <remarks>
/// Input shape only. Whether the name collides with an existing group, and whether the actor may
/// create one at all, are questions about the configuration and the caller; they belong to the
/// handler, which is the only thing holding a consistent view to answer them from.
/// </remarks>
internal static class CreateGroupValidator
{
    public static string? Validate(CreateGroupCommand command)
        => string.IsNullOrWhiteSpace(command.Name) ? "A group name is required." : null;
}
