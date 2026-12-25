namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Roles.CreateRole;

/// <summary>Input shape only. Catalogue membership of each key is checked by the handler.</summary>
internal static class CreateRoleValidator
{
    public static string? Validate(CreateRoleCommand command)
        => string.IsNullOrWhiteSpace(command.Name) ? "A role name is required." : null;
}
