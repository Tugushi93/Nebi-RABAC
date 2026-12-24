using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.PublicContracts;
using Nebi.AccessManagement.Infrastructure.Authorization;
using Nebi.AccessManagement.Infrastructure.Persistence;
using Nebi.AccessManagement.Infrastructure.Proxy;
using Nebi.AccessManagement.Infrastructure.Seed;

namespace Nebi.AccessManagement.Infrastructure;

/// <summary>
/// Registration entry point for the AccessManagement module's Infrastructure layer.
/// </summary>
public static class AccessManagementInfrastructureModule
{
    /// <param name="initialConfiguration">
    /// The configuration the store starts from. Supplied by the composition root so a test can
    /// start from a known state, and so a future persistent store can be swapped in here without
    /// touching a use case.
    /// </param>
    public static IServiceCollection AddAccessManagementInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        AccessConfigurationTables? initialConfiguration = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.Configure<ProxyAlignmentOptions>(configuration.GetSection(ProxyAlignmentOptions.SectionName));
        services.TryAddSingletonTimeProvider();

        // One store instance, registered under both its write port and the public read contract.
        // That is what makes AccessManagement and Authorization share one authoritative state
        // rather than two copies that have to be kept in step.
        services.AddSingleton(provider => ActivatorUtilities.CreateInstance<InMemoryAccessConfigurationStore>(
            provider,
            initialConfiguration ?? AccessConfigurationSeed.Create()));

        services.AddSingleton<IAccessConfigurationStore>(
            provider => provider.GetRequiredService<InMemoryAccessConfigurationStore>());

        services.AddSingleton<IAccessConfigurationReader>(
            provider => provider.GetRequiredService<InMemoryAccessConfigurationStore>());

        services.AddSingleton<IProxyRoutingInspector, ConfiguredProxyRoutingInspector>();
        services.AddScoped<IAdministrativeAuthorizer, AdministrativeAuthorizer>();
        services.AddScoped<IEffectiveAccessReader, EffectiveAccessReader>();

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
