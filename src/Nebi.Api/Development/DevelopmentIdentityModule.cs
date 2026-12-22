namespace Nebi.Api.Development;

/// <summary>
/// The Development Identity module: one registration, one mapping, one switch.
/// </summary>
/// <remarks>
/// <para>
/// It stands in for the identity provider during local development, so the end-to-end chain can
/// be driven by hand without one. It is a module of this host, not a second application: no extra
/// project, no second Kestrel, no separate port. It runs in the same process, off the same access
/// configuration, behind the same pipeline.
/// </para>
/// <para>
/// Three conditions must all hold before it exists at all:
/// </para>
/// <list type="number">
/// <item>the environment is Development;</item>
/// <item><c>DevelopmentIdentity:Enabled</c> is explicitly set;</item>
/// <item>the request comes from loopback.</item>
/// </list>
/// <para>
/// The first two are checked here, once, at startup: when either fails the provider is never
/// registered and the endpoints are never mapped, so in a deployed environment the routes do not
/// exist rather than existing and refusing. The third is checked per request, in the endpoints.
/// </para>
/// </remarks>
public static class DevelopmentIdentityModule
{
    public static IServiceCollection AddNebiDevelopmentIdentity(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var section = configuration.GetSection(DevelopmentIdentityOptions.SectionName);
        var settings = section.Get<DevelopmentIdentityOptions>() ?? new DevelopmentIdentityOptions();

        if (settings.Enabled && !environment.IsDevelopment())
        {
            // Same rule as the development signing key: a configuration file that travels further
            // than it was meant to stops the process, rather than quietly opening a token
            // endpoint in an environment nobody meant to open one in.
            throw new InvalidOperationException(
                $"{DevelopmentIdentityOptions.SectionName}:Enabled is set but the environment is " +
                $"'{environment.EnvironmentName}'. The Development Identity module is permitted in " +
                "Development only.");
        }

        if (!IsActive(settings, environment))
        {
            return services;
        }

        services.Configure<DevelopmentIdentityOptions>(section);

        // Scoped, because the access configuration reader it depends on is resolved per request.
        services.AddScoped<DevelopmentIdentityProvider>();

        return services;
    }

    /// <summary>Maps the module's endpoints, or nothing at all when it is not active.</summary>
    /// <remarks>
    /// Whether it is active is asked of the container rather than of the configuration a second
    /// time. Two reads of the same flag can disagree — they did, when one happened before a test
    /// host finished configuring itself and the other after — and the way that disagreement
    /// surfaces is an endpoint mapped against a service nobody registered. The registration is
    /// the single fact; this follows it.
    /// </remarks>
    public static WebApplication MapNebiDevelopmentIdentity(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (!app.Services.GetRequiredService<IServiceProviderIsService>().IsService(typeof(DevelopmentIdentityProvider)))
        {
            return app;
        }

        app.MapDevelopmentIdentityEndpoints();

        return app;
    }

    private static bool IsActive(DevelopmentIdentityOptions settings, IHostEnvironment environment)
        => settings.Enabled && environment.IsDevelopment();
}
