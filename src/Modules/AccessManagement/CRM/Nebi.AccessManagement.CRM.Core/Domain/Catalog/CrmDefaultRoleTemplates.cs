using static Nebi.AccessManagement.CRM.Core.Domain.Catalog.CrmPermissionCatalog;

namespace Nebi.AccessManagement.CRM.Core.Domain.Catalog;

/// <summary>
/// The roles CRM ships with, provisioned into an organization when the product is enabled for it.
/// </summary>
/// <remarks>
/// A template is what a Default role is created from, not an authorization role: no group holds
/// one and the decision engine never reads one. An organization may customise the permissions of
/// the role it was given without touching the template or any other organization copy.
/// </remarks>
public static class CrmDefaultRoleTemplates
{
    public const string Administrator = "tmpl-crm-administrator";
    public const string Operator = "tmpl-crm-operator";

    public static IReadOnlyList<CrmRoleTemplateDefinition> All { get; } =
    [
        new(
            Administrator,
            "CRM Administrator",
            [
                CustomerList,
                CustomerRead,
                CustomerCreate,
                CustomerUpdate
            ]),
        new(
            Operator,
            "CRM Operator",
            [
                CustomerList,
                CustomerRead
            ])
    ];
}
