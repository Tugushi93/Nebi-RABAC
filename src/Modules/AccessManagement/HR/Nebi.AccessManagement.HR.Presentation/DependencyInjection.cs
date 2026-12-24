using Microsoft.Extensions.DependencyInjection;

namespace Nebi.AccessManagement.HR.Presentation;

/// <summary>Registers the HR HTTP surface.</summary>
/// <remarks>
/// MVC does not find controllers in an assembly it was not told about, so the application part is
/// added here, by the assembly that owns the controller. A host that wants HR without its HTTP
/// surface leaves this call out.
/// </remarks>
public static class DependencyInjection
{
    public static IServiceCollection AddHRPresentation(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddControllers().AddApplicationPart(typeof(DependencyInjection).Assembly);

        return services;
    }
}
