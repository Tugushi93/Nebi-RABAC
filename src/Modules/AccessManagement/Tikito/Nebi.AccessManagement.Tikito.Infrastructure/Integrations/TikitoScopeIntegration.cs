using Nebi.AccessManagement.Tikito.Core.Domain;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.Tikito.Core.Domain.Services;

namespace Nebi.AccessManagement.Tikito.Infrastructure.Integrations;

/// <summary>
/// Publishes Tikito scope policy to the shared platform.
/// </summary>
/// <remarks>
/// <para>
/// The published declaration, not the rule. What reach Tikito can express is decided by
/// <see cref="TikitoScopePolicy"/>, which is domain policy; this class is what Tikito hands to whoever
/// composes it with the platform. It implements no platform interface, so Tikito builds without the
/// platform's assembly; the composition root adapts it.
/// </para>
/// <para>
/// The platform knows nothing about which products declare a reach; a product that is not
/// composed simply is not there.
/// </para>
/// </remarks>
public sealed class TikitoScopeIntegration
{
    public string ProductId => TikitoProduct.Id;

    public IReadOnlySet<ScopeKind> SupportedScopeKinds => TikitoScopePolicy.SupportedScopeKinds;
}
