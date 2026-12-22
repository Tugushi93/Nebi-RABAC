using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Nebi.AccessManagement.Core.PublicContracts;
using Nebi.AccessManagement.Core;
using Nebi.AccessManagement.Infrastructure;
using Nebi.AccessManagement.Presentation;
using Nebi.Api.Authentication;
using Nebi.Api.Development;
using Nebi.Api.Gateway;
using Nebi.Api.OpenApi;
using Nebi.Api.Startup;
using Nebi.Authorization.DataAccess;
using Nebi.Authorization.Endpoints;
using Nebi.Authorization.Proxy;
using Nebi.Authorization;

namespace Nebi.Api;

/// <summary>
/// The single deployable: one Kestrel server, one composition root, one container.
/// </summary>
/// <remarks>
/// <para>
/// Three modules run in this one process.
/// </para>
/// <list type="bullet">
/// <item><b>AccessManagement</b> is the control plane. It owns access configuration.</item>
/// <item><b>Authorization</b> is the data plane. It evaluates that configuration.</item>
/// <item><b>Authorization Proxy</b> is the gateway. It authenticates the caller, resolves product,
/// organization and permission, asks for a decision and forwards through YARP.</item>
/// </list>
/// <para>
/// They are module boundaries, not service boundaries. The proxy obtains decisions through
/// <see cref="IAuthorizationDecisionProvider"/>, which this host implements as a direct call into
/// the Authorization module: no loopback HTTP, no second copy of the configuration, no network
/// failure mode between two halves of the same process.
/// </para>
/// <para>
/// This is the only project that references all three. Each module registers its own internals
/// through one entry point, so the host wires modules rather than reaching into them.
/// </para>
/// </remarks>
public static class NebiApiHost
{
    public static WebApplication Create(
        WebApplicationOptions options,
        Action<WebApplicationBuilder>? configureBuilder = null,
        AccessConfigurationTables? initialConfiguration = null)
    {
        var builder = WebApplication.CreateBuilder(options);

        // Proxy deployment configuration. Loaded once; reloadOnChange stays off so two requests a
        // second apart cannot be judged by different rules. Environment overlays come last.
        builder.Configuration
            .AddJsonFile("products.json", optional: false, reloadOnChange: false)
            .AddJsonFile("reverseproxy.json", optional: false, reloadOnChange: false)
            .AddJsonFile("permissions.json", optional: false, reloadOnChange: false)
            .AddJsonFile($"products.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: false)
            .AddJsonFile($"reverseproxy.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: false)
            .AddJsonFile($"permissions.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: false);

        builder.Logging.ClearProviders();
        builder.Logging.AddJsonConsole(console =>
        {
            console.IncludeScopes = true;
            console.JsonWriterOptions = new System.Text.Json.JsonWriterOptions { Indented = false };
        });

        // ---- modules ------------------------------------------------------------------------
        builder.Services.AddAccessManagementCore();
        builder.Services.AddAccessManagementInfrastructure(builder.Configuration, initialConfiguration);
        builder.Services.AddNebiAuthorizationCore();
        builder.Services.AddAuthorizationInfrastructure();
        builder.Services.AddNebiAuthorizationProxy(builder.Configuration);

        // The proxy asks; the Authorization module answers; the host introduces them.
        builder.Services.AddScoped<IAuthorizationDecisionProvider, InProcessAuthorizationDecisionProvider>();

        builder.Services.Configure<AuthorizationEndpointOptions>(
            builder.Configuration.GetSection(AuthorizationEndpointOptions.SectionName));

        // ---- host concerns -------------------------------------------------------------------
        builder.Services.AddNebiAuthentication(builder.Configuration, builder.Environment);
        builder.Services.AddNebiDevelopmentIdentity(builder.Configuration, builder.Environment);
        builder.Services.AddNebiOpenApi();
        builder.Services.AddProblemDetails();
        builder.Services.AddHealthChecks();

        configureBuilder?.Invoke(builder);

        var app = builder.Build();

        // ---- pipeline -------------------------------------------------------------------------
        app.UseExceptionHandler();

        if (app.Environment.IsDevelopment())
        {
            // Before routing: the Swagger UI assets are served by middleware, so anything after
            // the not-found contract would be answered 404 by it first.
            app.UseNebiSwaggerUi();
        }

        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();


        // ---- endpoints ------------------------------------------------------------------------
        app.MapAccessManagementEndpoints();
        app.MapAuthorizationEndpoints();
        app.MapNebiDevelopmentIdentity();
        app.MapNebiOpenApi();

        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
        app.MapHealthChecks("/health/ready").AllowAnonymous();

        // Last: the proxy routes are catch-alls under each product prefix, and every proxy
        // middleware lives inside this pipeline rather than at application level.
        app.MapNebiReverseProxy();

        // Last of all: matched by nothing else, so it cannot shadow a mapped endpoint or a proxy
        // route, and has no forwarder behind it.
        app.MapNebiNotFoundContract();

        return app;
    }

    /// <summary>
    /// Validates the deployment and reports where the product catalog and the proxy routing
    /// configuration disagree. Called by the entry point before the server starts listening.
    /// </summary>
    public static WebApplication ValidateAndReport(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.ValidateNebiConfiguration();
        ProxyAlignmentReporter.Report(app.Services, app.Logger);

        return app;
    }
}
