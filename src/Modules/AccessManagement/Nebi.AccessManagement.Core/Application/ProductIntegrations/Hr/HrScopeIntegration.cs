using Nebi.AccessManagement.Core.Domain.Entities;

namespace Nebi.AccessManagement.Core.Application.ProductIntegrations.Hr;

/// <summary>
/// HR scope configuration.
/// </summary>
/// <remarks>
/// <para>
/// HR is the product with employee records, so it is the product where a Person dimension scope
/// can be expressed: one named employee, a department, everyone in the organization, or the
/// caller themselves. It also reaches brands, for reporting.
/// </para>
/// <para>
/// Organizational structure is expressed through Directory Groups. A unit, a unit including its
/// descendants, and an ad-hoc group are all named the same way — by naming the prepared group —
/// so HR declares one kind for all three and the directory decides what each one contains.
/// </para>
/// </remarks>
public sealed class HrScopeIntegration : IProductScopeIntegration
{
    public const string HrProductId = "hr";

    public string ProductId => HrProductId;

    public IReadOnlySet<ScopeKind> SupportedScopeKinds { get; } = new HashSet<ScopeKind>
    {
        ScopeKind.Person,
        ScopeKind.DirectoryGroup,
        ScopeKind.EveryoneInOrganization,
        ScopeKind.Self,
        ScopeKind.HolderGroup,
        ScopeKind.Brand,
        ScopeKind.AllBrandsOfOrganization
    };
}
