using Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.AccessManagement.HR.Core.Domain.Catalog;

/// <summary>
/// The permission keys HR checks, and what each one is evaluated over.
/// </summary>
/// <remarks>
/// <para>
/// These are HR own facts. Which key a HR endpoint demands, and whether that key names a
/// target, are decided by HR code and nothing else. The shared platform stores the rows and has
/// no opinion about what they mean.
/// </para>
/// <para>
/// Declared here and checked against the live configuration at startup. A key this module
/// believes in that the configuration does not carry is a deployment that would refuse a
/// permission the product own code depends on, which is better found at startup than by the
/// administrator who cannot attach it.
/// </para>
/// <para>
/// <c>hr.employee.list</c> is a collection permission over the Person dimension: a user lists
/// only the employees inside their reach. It is resolved through <c>POST /authz/resolve-scope</c>
/// rather than decided over one target, and it is independent of <c>hr.employee.read</c>:
/// neither key implies the other. <c>hr.profile.read</c> is the one key with no dimension.
/// </para>
/// </remarks>
public static class HrPermissionCatalog
{
    public const string ProfileRead = "hr.profile.read";
    public const string EmployeeList = "hr.employee.list";
    public const string EmployeeRead = "hr.employee.read";
    public const string EmployeeUpdate = "hr.employee.update";
    public const string VacationApprove = "hr.vacation.approve";
    public const string ReportRead = "hr.report.read";
    public const string BrandReportRead = "hr.brand-report.read";
    public const string EmployeeDelete = "hr.employee.delete";

    public static IReadOnlyList<HrPermissionDefinition> All { get; } =
    [
        new(ProfileRead, ScopeDimension.None, EntityStatus.Active),
        new(EmployeeList, ScopeDimension.Person, EntityStatus.Active),
        new(EmployeeRead, ScopeDimension.Person, EntityStatus.Active),
        new(EmployeeUpdate, ScopeDimension.Person, EntityStatus.Active),
        new(VacationApprove, ScopeDimension.Person, EntityStatus.Active),
        new(ReportRead, ScopeDimension.Person, EntityStatus.Active),
        new(BrandReportRead, ScopeDimension.Brand, EntityStatus.Active),
        new(EmployeeDelete, ScopeDimension.Person, EntityStatus.Disabled)
    ];
}
