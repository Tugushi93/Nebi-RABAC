namespace Nebi.AccessManagement.HR.Core.Domain;

/// <summary>The HR product identifier.</summary>
/// <remarks>
/// The one place the string lives. Nothing in the shared platform names it: a deployment without
/// HR drops this assembly and the line that registers it, and the platform does not notice.
/// </remarks>
public static class HrProduct
{
    public const string Id = "hr";
}
