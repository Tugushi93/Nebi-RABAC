using Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.AccessManagement.CRM.Core.Domain.Catalog;

/// <summary>
/// The permission keys CRM checks, and what each one is evaluated over.
/// </summary>
/// <remarks>
/// <para>
/// These are CRM own facts. Which key a CRM endpoint demands, and whether that key names a
/// target, are decided by CRM code and nothing else. The shared platform stores the rows and has
/// no opinion about what they mean.
/// </para>
/// <para>
/// Declared here and checked against the live configuration at startup. A key this module
/// believes in that the configuration does not carry is a deployment that would refuse a
/// permission the product own code depends on, which is better found at startup than by the
/// administrator who cannot attach it.
/// </para>
/// </remarks>
public static class CrmPermissionCatalog
{
    public const string CustomerList = "crm.customer.list";
    public const string CustomerRead = "crm.customer.read";
    public const string CustomerCreate = "crm.customer.create";
    public const string CustomerUpdate = "crm.customer.update";

    public static IReadOnlyList<CrmPermissionDefinition> All { get; } =
    [
        new(CustomerList, ScopeDimension.None, EntityStatus.Active),
        new(CustomerRead, ScopeDimension.None, EntityStatus.Active),
        new(CustomerCreate, ScopeDimension.None, EntityStatus.Active),
        new(CustomerUpdate, ScopeDimension.None, EntityStatus.Active)
    ];
}
