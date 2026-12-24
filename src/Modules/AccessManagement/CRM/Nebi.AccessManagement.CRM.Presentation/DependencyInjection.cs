using Microsoft.Extensions.DependencyInjection;

namespace Nebi.AccessManagement.CRM.Presentation;

/// <summary>Registers the CRM HTTP surface.</summary>
/// <remarks>
/// MVC does not find controllers in an assembly it was not told about, so the application part is
/// added here, by the assembly that owns the controller. A host that wants CRM without its HTTP
/// surface leaves this call out.
/// </remarks>
public static class DependencyInjection
{
    public static IServiceCollection AddCRMPresentation(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddControllers().AddApplicationPart(typeof(DependencyInjection).Assembly);

        return services;
    }
}
