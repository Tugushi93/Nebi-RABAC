namespace Nebi.AccessManagement.MockData.Domain.Services;

/// <summary>
/// How a display name is compared when it has to be unique.
/// </summary>
/// <remarks>
/// <para>
/// Roles and groups are addressed by identifier everywhere, so a name is for people. Two names
/// that a person cannot tell apart are the same name: trailing spaces and capitalisation do not
/// make "Finance desk" and "finance desk " different desks, and an administrator choosing between
/// them in a list has no way to pick the right one.
/// </para>
/// <para>
/// The stored name keeps the capitalisation it was given. Only the comparison is normalised.
/// </para>
/// </remarks>
public static class DisplayNames
{
    /// <summary>The form a name is compared in. Never stored.</summary>
    public static string Normalize(string? name) => name?.Trim() ?? string.Empty;

    /// <summary>Whether two display names are the same name to a person reading them.</summary>
    public static bool Same(string? left, string? right)
        => string.Equals(Normalize(left), Normalize(right), StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a name is usable at all.</summary>
    public static bool IsBlank(string? name) => string.IsNullOrWhiteSpace(name);
}
