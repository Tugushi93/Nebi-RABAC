using Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.AccessManagement.Tikito.Core.Domain.Services;

/// <summary>
/// Which scope kinds mean anything in Tikito.
/// </summary>
/// <remarks>
/// Tikito's resources are tickets, and a ticket belongs to a brand. A reach is therefore a set
/// of brands — named one by one, or every brand of the organization — and nothing about people
/// or units: an HR-shaped row on a Tikito assignment would describe a reach the product can
/// never evaluate, so it is refused at configuration time rather than ignored at decision time.
/// </remarks>
internal static class TikitoScopePolicy
{
    public static IReadOnlySet<ScopeKind> SupportedScopeKinds { get; } = new HashSet<ScopeKind>
    {
        ScopeKind.Brand,
        ScopeKind.AllBrandsOfOrganization
    };
}
