using Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.AccessManagement.HR.Core.Domain.Services;

/// <summary>
/// The reach HR can express, and why each kind is expressible at all.
/// </summary>
/// <remarks>
/// <para>
/// A scope kind is only meaningful where the product has data to resolve it against. HR holds
/// employee records, so a Person reach can name one; it holds the directory, so a DirectoryGroup
/// reach can name a prepared set; it holds brands, so a Brand reach can name one. A product
/// without those records could not answer the question a scope row asks, which is why this list
/// belongs to HR rather than to the platform.
/// </para>
/// <para>
/// Organizational structure is expressed through Directory Groups. A unit, a unit including its
/// descendants, and an ad-hoc group are all named the same way, by naming the prepared group, so
/// HR declares one kind for all three and the directory decides what each contains.
/// </para>
/// <para>
/// This is domain policy, stated without reference to the platform contract that publishes it.
/// <see cref="Integrations.HrScopeIntegration"/> is the adapter; this is the rule.
/// </para>
/// </remarks>
internal static class HrScopePolicy
{
    public static IReadOnlySet<ScopeKind> SupportedScopeKinds { get; } = new HashSet<ScopeKind>
    {
        ScopeKind.Person,
        ScopeKind.DirectoryGroup,
        ScopeKind.EveryoneInOrganization,
        ScopeKind.Self,
        ScopeKind.Brand,
        ScopeKind.AllBrandsOfOrganization
    };
}
