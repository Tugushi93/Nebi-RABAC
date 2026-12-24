using Microsoft.Extensions.DependencyInjection;
using Nebi.AccessManagement.HR.Core.Application.Abstractions;
using Nebi.AccessManagement.HR.Infrastructure.Authorization;

namespace Nebi.AccessManagement.HR.Infrastructure;

/// <summary>
/// Registers the implementations of the ports HR.Core declares.
/// </summary>
/// <remarks>
/// HR registers nothing against the configuration store. There is exactly one authoritative
/// configuration, owned technically by the platform's infrastructure and read by the Authorization
/// engine; HR's use cases take the shared write port and the composition root resolves it from
/// that single registration. What HR owns here is how its own ports are answered.
/// </remarks>
public static class DependencyInjection
{
    public static IServiceCollection AddHRInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Administrative rights and effective permissions are answered by the real engine.
        services.AddScoped<IAdministrativeAuthorizer, AdministrativeAuthorizer>();
        services.AddScoped<IEffectiveAccessReader, EffectiveAccessReader>();

        return services;
    }
}
