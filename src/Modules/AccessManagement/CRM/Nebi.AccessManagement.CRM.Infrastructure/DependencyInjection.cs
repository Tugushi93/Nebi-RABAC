using Microsoft.Extensions.DependencyInjection;
using Nebi.AccessManagement.CRM.Core.Application.Abstractions;
using Nebi.AccessManagement.CRM.Infrastructure.Authorization;

namespace Nebi.AccessManagement.CRM.Infrastructure;

/// <summary>
/// Registers the implementations of the ports CRM.Core declares.
/// </summary>
/// <remarks>
/// CRM registers nothing against the configuration store. There is exactly one authoritative
/// configuration, owned technically by the platform's infrastructure and read by the Authorization
/// engine; CRM's use cases take the shared write port and the composition root resolves it from
/// that single registration. What CRM owns here is how its own ports are answered.
/// </remarks>
public static class DependencyInjection
{
    public static IServiceCollection AddCRMInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Administrative rights and effective permissions are answered by the real engine.
        services.AddScoped<IAdministrativeAuthorizer, AdministrativeAuthorizer>();
        services.AddScoped<IEffectiveAccessReader, EffectiveAccessReader>();

        return services;
    }
}
