using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Nebi.AccessManagement.MockData.Development;
using Microsoft.Extensions.DependencyInjection;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.Platform.Core.Application.Integrations;
using Nebi.AccessManagement.Platform.Infrastructure.Authorization;
using Nebi.AccessManagement.Platform.Infrastructure.Configuration;
using Nebi.AccessManagement.Platform.Infrastructure.Persistence;

namespace Nebi.AccessManagement.Platform.Infrastructure;

/// <summary>
/// Registers the platform's infrastructure: the one configuration store, the seed composer, the
/// proxy alignment reader and the adapters onto the Authorization engine.
/// </summary>
/// <remarks>
/// <para>
/// There is exactly one access configuration. Access Management writes it and the Authorization
/// engine reads it through the shared public read contract, in process. That store is registered
/// here, once, under both its write port and its read contract, so there is no second copy for the
/// two to disagree about and a change is visible to the next decision.
/// </para>
/// <para>
/// The products' infrastructure registers nothing against the store: their use cases take the
/// same write port, resolved from this one registration by the composition root. That is the
/// technical storage boundary, kept apart from business ownership of what is stored.
/// </para>
/// </remarks>
public static class DependencyInjection
{
    /// <param name="initialConfiguration">
    /// The configuration the store starts from. Supplied by the composition root so a test can
    /// start from a known state. When absent, the development seed is composed from the platform
    /// rows and whatever the registered product modules contribute.
    /// </param>
    public static IServiceCollection AddPlatformInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        AccessConfigurationTables? initialConfiguration = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.Configure<ProxyAlignmentOptions>(configuration.GetSection(ProxyAlignmentOptions.SectionName));
        services.Configure<SeedProfileOptions>(configuration.GetSection(SeedProfileOptions.SectionName));
        services.TryAddSingletonTimeProvider();

        services.AddSingleton(provider => ActivatorUtilities.CreateInstance<InMemoryAccessConfigurationStore>(
            provider,
            initialConfiguration ?? AccessConfigurationSeed.Compose(
                provider.GetServices<IAccessConfigurationSeedContribution>(),
                provider.GetRequiredService<IOptions<SeedProfileOptions>>().Value.Resolve())));

        services.AddSingleton<IAccessConfigurationStore>(
            provider => provider.GetRequiredService<InMemoryAccessConfigurationStore>());

        services.AddSingleton<IAccessConfigurationReader>(
            provider => provider.GetRequiredService<InMemoryAccessConfigurationStore>());

        services.AddSingleton<IProxyRoutingInspector, ConfiguredProxyRoutingInspector>();

        // Administrative rights and effective permissions are answered by the real engine.
        services.AddScoped<IAdministrativeAuthorizer, AdministrativeAuthorizer>();
        services.AddScoped<IEffectivePermissionReader, EffectivePermissionReader>();

        return services;
    }

    private static void TryAddSingletonTimeProvider(this IServiceCollection services)
    {
        if (services.All(descriptor => descriptor.ServiceType != typeof(TimeProvider)))
        {
            services.AddSingleton(TimeProvider.System);
        }
    }
}
