using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Common.Identity;
using Nebi.Authorization.Configuration;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.Features.GetEffectivePermissions;
using Nebi.Authorization.Proxy;
using Nebi.Authorization.Proxy.Forwarding;
using Nebi.Authorization.Proxy.Middleware;
using Nebi.Authorization.Proxy.Resolvers;
using Nebi.Authorization.Proxy.Routing;
using Yarp.ReverseProxy.Transforms.Builder;

namespace Nebi.Authorization;

/// <summary>
/// Everything the module publishes to a host: what to register, and what to map.
/// </summary>
/// <remarks>
/// <para>
/// One file rather than three extension classes split by the framework type they extend. The
/// three were organised by what their first parameter happened to be, which told a reader
/// nothing: what matters is that this is the module's single entry point, and that the host wires
/// modules rather than reaching into them. Most of the types registered below are internal, so
/// there is no second way in.
/// </para>
/// </remarks>
public static class DependencyInjection
{
    // ---- engine --------------------------------------------------------------------------------

    /// <summary>
    /// Registers the evaluation engine: the decision use cases and the facade in front of them.
    /// </summary>
    public static IServiceCollection AddNebiAuthorizationCore(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<DecideHandler>();
        services.AddScoped<GetEffectivePermissionsHandler>();
        services.AddScoped<IAuthorizationDecisionService, AuthorizationDecisionService>();

        return services;
    }

    // ---- gateway -------------------------------------------------------------------------------

    /// <summary>
    /// Registers the proxy: configuration snapshots, resolvers, the authorization handler and the
    /// YARP forwarder.
    /// </summary>
    /// <remarks>
    /// The decision provider is not registered here. The proxy declares what it needs decided
    /// through <see cref="IAuthorizationDecisionProvider"/> and the composition root supplies the
    /// implementation, which in this deployment calls the engine in process.
    /// </remarks>
    public static IServiceCollection AddNebiAuthorizationProxy(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddConfiguration(configuration);
        services.AddProductAndPermissionSnapshots();

        // Scoped, not singleton: it consumes the decision provider, which reaches the engine and
        // its per-request read. A singleton here would capture a scoped dependency.
        services.AddScoped<IAuthorizationHandler, AuthorizationHandler>();

        // Gives proxied requests the proxy error contract through the host's single
        // UseExceptionHandler. It declines anything that is not a proxied request, so the rest of
        // the application keeps the host's own problem details.
        services.AddExceptionHandler<ProxyExceptionHandler>();

        services.AddNebiReverseProxy(configuration);

        return services;
    }

    private static void AddConfiguration(this IServiceCollection services, IConfiguration configuration)
    {
        // products.json and permissions.json are bound from the root configuration, which the
        // host composes from the JSON files. Nothing re-reads a file per request: the snapshots
        // below are built once and injected as singletons.
        services.Configure<ProductCatalogOptions>(configuration);
        services.Configure<PermissionManifestOptions>(configuration);
        services.Configure<ForwardingOptions>(configuration.GetSection(ConfigurationSections.Forwarding));
        services.Configure<ObservabilityOptions>(configuration.GetSection(ConfigurationSections.Observability));
        services.Configure<ProxyIdentityOptions>(configuration.GetSection(ProxyIdentityOptions.SectionName));
        services
            .AddOptions<OrganizationContextOptions>()
            .Bind(configuration.GetSection(ConfigurationSections.OrganizationContext))
            .ValidateOnStart();

        services.AddSingleton<IValidateOptions<OrganizationContextOptions>, OrganizationContextOptionsValidator>();
    }

    private static void AddProductAndPermissionSnapshots(this IServiceCollection services)
    {
        services.AddSingleton(provider =>
            ProductCatalogFactory.Create(provider.GetRequiredService<IOptions<ProductCatalogOptions>>().Value));

        services.AddSingleton(provider => PermissionManifestFactory.Create(
            provider.GetRequiredService<IOptions<PermissionManifestOptions>>().Value,
            provider.GetRequiredService<ProductCatalog>()));

        services.AddSingleton<StartupConfigurationValidator>();
        services.AddSingleton<IProductResolver, ProductResolver>();
        services.AddSingleton<IPermissionResolver, PermissionResolver>();
        services.AddSingleton<IOrganizationContextResolver, OrganizationContextResolver>();
        services.AddSingleton<IUserIdentityResolver, UserIdentityResolver>();
    }

    private static void AddNebiReverseProxy(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddReverseProxy()
            .LoadFromConfig(configuration.GetSection(ConfigurationSections.ReverseProxy));

        services.AddSingleton<ITransformProvider, IdentityForwardingTransformProvider>();
    }

    // ---- pipeline ------------------------------------------------------------------------------

    /// <summary>
    /// Maps the reverse proxy, with every proxy stage inside its pipeline.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Nothing the proxy does runs at application level. In a single deployable that matters:
    /// application-level proxy middleware would also wrap the Access Management API, which has
    /// its own authorization, its own error contract and no use for an identity header sanitizer.
    /// Everything here is scoped to requests that matched a proxy route.
    /// </para>
    /// <para>
    /// Three stages, in a deliberate order. Correlation comes first so every line after it carries
    /// an identifier. The sanitizer runs before anything can read a client-supplied identity
    /// header. Then the gate, which owns the whole authorization use case.
    /// </para>
    /// <para>
    /// Exception handling is not here. The host has one <c>UseExceptionHandler</c> for the whole
    /// application, and <see cref="ProxyExceptionHandler"/> gives proxied requests the same error
    /// contract.
    /// </para>
    /// <para>
    /// The forwarder sits at the end of this pipeline, so a stage that does not call the next
    /// delegate has, by construction, prevented forwarding. There is no second path to the
    /// destination product.
    /// </para>
    /// </remarks>
    public static WebApplication MapNebiReverseProxy(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapReverseProxy(proxyPipeline =>
        {
            proxyPipeline.UseMiddleware<CorrelationIdMiddleware>();
            proxyPipeline.UseMiddleware<InboundHeaderSanitizerMiddleware>();
            proxyPipeline.UseMiddleware<ProxyAuthorizationMiddleware>();
        });

        return app;
    }

    /// <summary>
    /// Answers requests that matched no route with the standardized error contract.
    /// </summary>
    /// <remarks>
    /// A fallback matches only when nothing else did, so it cannot shadow Swagger, health checks,
    /// the Access Management API, the development identity endpoints or any proxy route — and it
    /// cannot become a path to a product, because it has no forwarder behind it. Status-code pages
    /// were the alternative and are the wrong tool: they cannot tell "no route matched" from "a
    /// route matched and answered 404", so they would rewrite an Access Management not-found into
    /// the proxy's contract.
    /// </remarks>
    public static WebApplication MapNebiNotFoundContract(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapFallback(static context => ProblemResponseWriter.WriteAsync(context, ReasonCodes.RouteNotFound))
            .AllowAnonymous()
            .ExcludeFromDescription();

        return app;
    }

    /// <summary>
    /// Runs the cross-configuration validation and throws if the deployment is inconsistent.
    /// Called before the server starts listening, so an invalid deployment never serves traffic.
    /// </summary>
    public static WebApplication ValidateNebiConfiguration(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.Services.GetRequiredService<StartupConfigurationValidator>().Validate();

        return app;
    }
}

/// <summary>
/// The facade behind <see cref="IAuthorizationDecisionService"/>. It routes to the use case that
/// owns each capability and holds no logic of its own.
/// </summary>
internal sealed class AuthorizationDecisionService : IAuthorizationDecisionService
{
    private readonly DecideHandler _decide;
    private readonly GetEffectivePermissionsHandler _effectivePermissions;

    public AuthorizationDecisionService(DecideHandler decide, GetEffectivePermissionsHandler effectivePermissions)
    {
        _decide = decide;
        _effectivePermissions = effectivePermissions;
    }

    public AuthorizationDecisionResult Decide(AuthorizationDecisionInput input) => _decide.Handle(input);

    public EffectivePermissionsResult GetEffectivePermissions(EffectivePermissionsInput input)
        => _effectivePermissions.Handle(input);
}
