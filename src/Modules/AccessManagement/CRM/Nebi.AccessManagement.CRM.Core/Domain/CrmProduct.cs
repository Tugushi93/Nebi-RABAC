namespace Nebi.AccessManagement.CRM.Core.Domain;

/// <summary>The CRM product identifier.</summary>
/// <remarks>
/// The one place the string lives. Nothing in the shared platform names it: a deployment without
/// CRM drops this assembly and the line that registers it, and the platform does not notice.
/// </remarks>
public static class CrmProduct
{
    public const string Id = "crm";
}
