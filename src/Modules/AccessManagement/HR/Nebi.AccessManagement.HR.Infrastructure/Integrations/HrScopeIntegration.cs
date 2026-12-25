using Nebi.AccessManagement.HR.Core.Domain;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.HR.Core.Domain.Services;

namespace Nebi.AccessManagement.HR.Infrastructure.Integrations;

/// <summary>
/// Publishes HR scope policy to the shared platform.
/// </summary>
/// <remarks>
/// <para>
/// The published declaration, not the rule. What reach HR can express is decided by
/// <see cref="HrScopePolicy"/>, which is domain policy; this class is what HR hands to whoever
/// composes it with the platform. It implements no platform interface, so HR builds without the
/// platform's assembly; the composition root adapts it.
/// </para>
/// <para>
/// The platform knows nothing about which products declare a reach; a product that is not
/// composed simply is not there.
/// </para>
/// </remarks>
public sealed class HrScopeIntegration
{
    public string ProductId => HrProduct.Id;

    public IReadOnlySet<ScopeKind> SupportedScopeKinds => HrScopePolicy.SupportedScopeKinds;
}
