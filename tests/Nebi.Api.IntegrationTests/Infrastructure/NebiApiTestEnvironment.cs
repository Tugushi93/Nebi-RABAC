using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nebi.Api;
using Nebi.Authorization;

namespace Nebi.Api.IntegrationTests.Infrastructure;

/// <summary>
/// The whole system: one application, on one real server, in front of a real destination product.
/// </summary>
/// <remarks>
/// <para>
/// Both module surfaces are served by the same host on the same port. The administrative client
/// and the product client are two clients of one application, which is what the deployment now
/// is: the Access Management API, the authorization decision and the YARP forwarder all run in
/// one process, and the decision is reached by a method call rather than a loopback request.
/// </para>
/// <para>
/// Nothing about access configuration or decisions is stubbed. The only substitution is the
/// authentication scheme.
/// </para>
/// </remarks>
public sealed class NebiApiTestEnvironment : IAsyncLifetime
{
    private WebApplication _upstream = null!;
    private WebApplication _app = null!;

    private readonly ConcurrentQueue<string> _upstreamPaths = new();

    /// <summary>Calls the Access Management API.</summary>
    public HttpClient Admin { get; private set; } = null!;

    /// <summary>Calls a protected product route, which the same host forwards through YARP.</summary>
    public HttpClient Proxy { get; private set; } = null!;

    /// <summary>Paths that actually reached the destination product.</summary>
    public IReadOnlyList<string> ForwardedPaths => [.. _upstreamPaths];

    public bool Forwarded => !_upstreamPaths.IsEmpty;

    public void ClearForwarded() => _upstreamPaths.Clear();

    public async Task InitializeAsync()
    {
        _upstream = await StartUpstreamAsync();
        _app = await StartApplicationAsync(AddressOf(_upstream));

        var address = new Uri(AddressOf(_app));

        Admin = new HttpClient { BaseAddress = address };
        Proxy = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = address };
    }

    public async Task DisposeAsync()
    {
        Admin?.Dispose();
        Proxy?.Dispose();

        foreach (var app in new[] { _app, _upstream })
        {
            if (app is not null)
            {
                await app.StopAsync();
                await app.DisposeAsync();
            }
        }
    }

    // ---- requests -----------------------------------------------------------------------------

    /// <summary>An administrative request, acting as a seeded Access Manager.</summary>
    public HttpRequestMessage AdminRequest(
        HttpMethod method,
        string path,
        string actor = "user-keti",
        string organizations = "org-a",
        HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = content };
        request.Headers.Add(TestIdentityHandler.UserHeader, actor);
        request.Headers.Add(TestIdentityHandler.OrganizationsHeader, organizations);
        return request;
    }

    /// <summary>
    /// An Access Management use case call: POST to the action, with the whole input as one body.
    /// </summary>
    /// <param name="action">The path under <c>/api/access-management</c>, such as "/groups/create".</param>
    public HttpRequestMessage AdminPost(
        string action,
        object? body = null,
        string actor = "user-keti",
        string organizations = "org-a")
        => AdminRequest(
            HttpMethod.Post,
            "/api/access-management" + action,
            actor,
            organizations,
            body is null ? null : Json(body));

    /// <summary>A product request through the forwarding pipeline.</summary>
    public HttpRequestMessage ProductRequest(
        HttpMethod method,
        string path,
        string user,
        string organization = "org-a",
        string? memberships = null,
        HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = content };
        request.Headers.Add(TestIdentityHandler.UserHeader, user);
        request.Headers.Add(TestIdentityHandler.OrganizationsHeader, memberships ?? organization);
        request.Headers.Add("X-Nebi-Active-Organization", organization);
        return request;
    }

    public async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    public static JsonContent Json<T>(T value) => JsonContent.Create(value);

    // ---- hosts --------------------------------------------------------------------------------

    private async Task<WebApplication> StartUpstreamAsync()
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            ContentRootPath = AppContext.BaseDirectory
        });

        builder.Logging.ClearProviders();

        var app = builder.Build();
        app.Urls.Add("http://127.0.0.1:0");

        app.Run(async context =>
        {
            _upstreamPaths.Enqueue(context.Request.Path.Value ?? string.Empty);
            context.Response.StatusCode = StatusCodes.Status200OK;
            await context.Response.WriteAsync("product:" + context.Request.Path);
        });

        await app.StartAsync();
        return app;
    }

    private static async Task<WebApplication> StartApplicationAsync(string upstreamAddress)
    {
        var app = NebiApiHost.Create(
            new WebApplicationOptions
            {
                ContentRootPath = Path.Combine(AppContext.BaseDirectory, "TestConfiguration"),
                EnvironmentName = "IntegrationTest",
                ApplicationName = typeof(NebiApiHost).Assembly.GetName().Name
            },
            builder =>
            {
                builder.Logging.ClearProviders();

                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Authentication:Authority"] = "https://identity.test/",
                    ["Authentication:ValidIssuers:0"] = "https://identity.test/",
                    ["Authentication:ValidAudiences:0"] = "nebi.access-control",
                    ["Authentication:RequireHttpsMetadata"] = "false",
                    ["ProxyAlignment:RoutableProducts:0"] = "hr",
                    ["ProxyAlignment:RoutableProducts:1"] = "crm",
                    ["ProxyAlignment:RoutableProducts:2"] = "legacy",
                    ["ReverseProxy:Clusters:hr-cluster:Destinations:primary:Address"] = upstreamAddress,
                    ["ReverseProxy:Clusters:crm-cluster:Destinations:primary:Address"] = upstreamAddress,
                    ["ReverseProxy:Clusters:legacy-cluster:Destinations:primary:Address"] = upstreamAddress
                });

                builder.Host.UseDefaultServiceProvider(options =>
                {
                    options.ValidateScopes = true;
                    options.ValidateOnBuild = true;
                });

                UseTestIdentity(builder.Services);
            });

        app.ValidateNebiConfiguration();

        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        return app;
    }

    private static void UseTestIdentity(IServiceCollection services)
    {
        services
            .AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, TestIdentityHandler>(TestIdentityHandler.SchemeName, _ => { });

        services.PostConfigure<AuthenticationOptions>(options =>
        {
            options.DefaultScheme = TestIdentityHandler.SchemeName;
            options.DefaultAuthenticateScheme = TestIdentityHandler.SchemeName;
            options.DefaultChallengeScheme = TestIdentityHandler.SchemeName;
        });
    }

    private static string AddressOf(WebApplication app)
        => app.Services
            .GetRequiredService<IServer>()
            .Features
            .Get<IServerAddressesFeature>()!
            .Addresses
            .First();
}
