using Microsoft.Extensions.DependencyInjection;

namespace Nebi.AccessManagement.Tikito.Presentation;

/// <summary>Registers the Tikito HTTP surface.</summary>
/// <remarks>
/// MVC does not find controllers in an assembly it was not told about, so the application part is
/// added here, by the assembly that owns the controller. A host that wants Tikito without its HTTP
/// surface leaves this call out.
/// </remarks>
public static class DependencyInjection
{
    public static IServiceCollection AddTikitoPresentation(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddControllers().AddApplicationPart(typeof(DependencyInjection).Assembly);

        return services;
    }
}
