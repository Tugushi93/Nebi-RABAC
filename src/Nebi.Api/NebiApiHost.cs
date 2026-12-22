using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Nebi.AccessManagement.Core;
using Nebi.AccessManagement.Core.PublicContracts;
using Nebi.AccessManagement.Infrastructure;
using Nebi.AccessManagement.Presentation;
using Nebi.Api.Authentication;
using Nebi.Api.Development;
using Nebi.Api.OpenApi;
using Nebi.Authorization;
using Nebi.Authorization.DataAccess;
using Nebi.Authorization.Endpoints;

namespace Nebi.Api;

/// <summary>
/// The single deployable: one Kestrel server, one composition root, one container.
/// </summary>
/// <remarks>
/// <para>
/// Two modules run in this one process.
/// </para>
/// <list type="bullet">
/// <item><b>AccessManagement</b> is the control plane. It owns access configuration.</item>
/// <item><b>Authorization</b> is the data plane. It evaluates that configuration and answers
/// <c>POST /authz/decide</c>.</item>
/// </list>
/// <para>
/// This host does not route or forward product traffic. Each Nebi product runs its own gateway
/// with its own authorization middleware, which calls the decision endpoint over HTTP and
/// enforces the answer itself. What used to be a reverse proxy in front of the products is now
/// a decision service beside them.
/// </para>
/// <para>
/// They are module boundaries, not service boundaries: AccessManagement writes the configuration
/// and Authorization reads it through the module's public read contract, in process. This is the
/// only project that references both, so the host wires modules rather than reaching into them.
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
        builder.Services.AddNebiAuthorization(builder.Configuration);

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

        // Before routing, so every request carries an identifier: the decision endpoint, the
        // Access Management API and the development endpoints alike.
        app.UseNebiCorrelationId();

        if (app.Environment.IsDevelopment())
        {
            // Before routing: the Swagger UI assets are served by middleware.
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

        return app;
    }
}
