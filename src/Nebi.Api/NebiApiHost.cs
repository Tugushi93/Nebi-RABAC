using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Nebi.AccessManagement.Chat.Core;
using Nebi.AccessManagement.Chat.Infrastructure;
using Nebi.AccessManagement.Chat.Presentation;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.CRM.Core;
using Nebi.AccessManagement.CRM.Infrastructure;
using Nebi.AccessManagement.CRM.Presentation;
using Nebi.AccessManagement.HR.Core;
using Nebi.AccessManagement.HR.Infrastructure;
using Nebi.AccessManagement.HR.Presentation;
using Nebi.AccessManagement.Platform.Core;
using Nebi.AccessManagement.Platform.Core.Application.Integrations;
using Nebi.AccessManagement.Platform.Infrastructure;
using Nebi.AccessManagement.Platform.Presentation;
using Nebi.AccessManagement.Tikito.Core;
using Nebi.AccessManagement.Tikito.Infrastructure;
using Nebi.AccessManagement.Tikito.Presentation;
using Nebi.Api.Composition;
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
/// One modular monolith runs in this process.
/// </para>
/// <list type="bullet">
/// <item><b>Access Management</b> is the control plane: four modules, each three assemblies
/// (Core, Infrastructure, Presentation). The platform administers organizations and their
/// subscriptions and owns the one configuration store; HR, CRM and Chat each own their workflows,
/// their adapters and their controller, end to end. The one assembly they all share is the
/// configuration model the Authorization engine reads.</item>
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

        // ---- the platform tier ------------------------------------------------------------------
        //
        // Its Infrastructure owns the one configuration store, under both the write port the
        // modules commit through and the read contract the Authorization engine reads through.
        builder.Services.AddPlatformCore();
        builder.Services.AddPlatformInfrastructure(builder.Configuration, initialConfiguration);
        builder.Services.AddPlatformPresentation();

        builder.Services.AddNebiAuthorizationCore();
        builder.Services.AddAuthorizationInfrastructure();
        builder.Services.AddNebiAuthorization(builder.Configuration);

        // ---- products -------------------------------------------------------------------------
        //
        // Which products this deployment has, stated once, here. Neither the kernel nor the
        // platform module names any of them: they work with whatever implements the product
        // contracts, so removing a product from a deployment is a line in this list plus a
        // project reference, rather than a change to shared logic.
        //
        // Each product is three registrations, one per assembly. They are separate
        // implementations on purpose: HR, CRM, Chat and Tikito are independently owned workflows that
        // happen to look alike today, and forcing them through one generic handler is what would
        // stop any one of them from changing, or being sold, on its own.
        builder.Services.AddHRCore();
        builder.Services.AddHRInfrastructure();
        builder.Services.AddHRPresentation();

        builder.Services.AddCRMCore();
        builder.Services.AddCRMInfrastructure();
        builder.Services.AddCRMPresentation();

        builder.Services.AddChatCore();
        builder.Services.AddChatInfrastructure();
        builder.Services.AddChatPresentation();

        builder.Services.AddTikitoCore();
        builder.Services.AddTikitoInfrastructure();
        builder.Services.AddTikitoPresentation();

        // What each product declares about itself, handed to the platform. The products do not
        // reference the platform; this is the one place that knows both.
        builder.Services.AddProductIntegrations(builder.Configuration);

        // ---- the HTTP surface -------------------------------------------------------------------
        //
        // Every module added its own controller as an application part. What is decided here is
        // the one thing that has to be the same across all of them: the shape of a refusal.
        builder.Services.AddControllers();
        builder.Services.AddAccessManagementErrorContract();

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

        // The configuration and the registered product modules have to agree. A ScopedRbac
        // product whose module was left unregistered would otherwise serve traffic looking
        // healthy while every scope-bearing decision in it quietly answered no_scope_row.
        app.Services.GetRequiredService<ProductIntegrationStartupValidator>().Validate();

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
        //
        // Access Management is attribute-routed controllers, one per module, each in its own
        // assembly. Authorization and the development identity endpoints are minimal APIs and
        // stay as they are: neither is part of this refactoring.
        app.MapControllers();
        app.MapAuthorizationEndpoints();
        app.MapNebiDevelopmentIdentity();
        app.MapNebiOpenApi();

        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
        app.MapHealthChecks("/health/ready").AllowAnonymous();

        return app;
    }

    /// <summary>
    /// One ProblemDetails shape for a request that never reaches a handler.
    /// </summary>
    /// <remarks>
    /// A request that fails model binding produces no OperationResult, so by default it would
    /// answer in ASP.NET Core's own validation shape while every other refusal in Access
    /// Management answers in ProblemDetails with an <c>errorCode</c>. The modules each map their
    /// own results; this is the host's half of the same contract, kept here because it is an MVC
    /// option and there is one MVC pipeline.
    /// </remarks>
    private static IServiceCollection AddAccessManagementErrorContract(this IServiceCollection services)
        => services.Configure<ApiBehaviorOptions>(options =>
            options.InvalidModelStateResponseFactory = context =>
            {
                var detail = string.Join(
                    " ",
                    context.ModelState
                        .SelectMany(entry => entry.Value?.Errors ?? [])
                        .Select(error => error.ErrorMessage)
                        .Where(message => !string.IsNullOrWhiteSpace(message)));

                var problem = context.HttpContext.RequestServices
                    .GetRequiredService<ProblemDetailsFactory>()
                    .CreateProblemDetails(
                        context.HttpContext,
                        statusCode: StatusCodes.Status400BadRequest,
                        title: "Bad Request",
                        detail: string.IsNullOrWhiteSpace(detail) ? "The request could not be read." : detail);

                problem.Extensions["errorCode"] = OperationErrorCodes.ValidationFailed;

                return new ObjectResult(problem)
                {
                    StatusCode = StatusCodes.Status400BadRequest,
                    ContentTypes = { "application/problem+json" }
                };
            });
}
