using static Nebi.AccessManagement.HR.Core.Domain.Catalog.HrPermissionCatalog;

namespace Nebi.AccessManagement.HR.Core.Domain.Catalog;

/// <summary>
/// The roles HR ships with, provisioned into an organization when the product is enabled for it.
/// </summary>
/// <remarks>
/// A template is what a Default role is created from, not an authorization role: no group holds
/// one and the decision engine never reads one. An organization may customise the permissions of
/// the role it was given without touching the template or any other organization copy.
/// </remarks>
public static class HrDefaultRoleTemplates
{
    public const string Manager = "tmpl-hr-manager";
    public const string Viewer = "tmpl-hr-viewer";
    public const string BrandReporting = "tmpl-hr-brand-reporting";

    public static IReadOnlyList<HrRoleTemplateDefinition> All { get; } =
    [
        new(
            Manager,
            "HR Manager",
            [
                ProfileRead,
                EmployeeList,
                EmployeeRead,
                EmployeeUpdate,
                VacationApprove,
                ReportRead
            ]),
        new(
            Viewer,
            "HR Viewer",
            [
                ProfileRead,
                EmployeeList,
                EmployeeRead
            ]),
        new(
            BrandReporting,
            "HR Brand Reporting",
            [
                BrandReportRead
            ])
    ];
}
