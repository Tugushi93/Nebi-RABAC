using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Nebi.Api;

namespace Nebi.Api.IntegrationTests.Infrastructure;

/// <summary>
/// The whole application on one real server: the Access Management API and the decision endpoint.
/// </summary>
/// <remarks>
/// <para>
/// There is no upstream product and no forwarding here. Nebi no longer routes product traffic —
/// each product runs its own gateway and calls <c>POST /authz/decide</c> — so what these tests
/// drive is exactly what a product gateway would: change configuration through the Access
/// Management API, then ask the decision endpoint what the answer is now.
/// </para>
/// <para>
/// Nothing about access configuration or decisions is stubbed. The only substitution is the
/// authentication scheme used by the Access Management API.
/// </para>
/// </remarks>
public sealed class NebiApiTestEnvironment : IAsyncLifetime
{
    private WebApplication _app = null!;

    /// <summary>Calls the Access Management API.</summary>
    public HttpClient Admin { get; private set; } = null!;

    /// <summary>Calls the decision endpoint, the way a product gateway would.</summary>
    public HttpClient Decisions { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        _app = await StartApplicationAsync();

        var address = new Uri(AddressOf(_app));

        Admin = new HttpClient { BaseAddress = address };
        Decisions = new HttpClient { BaseAddress = address };
    }

    public async Task DisposeAsync()
    {
        Admin?.Dispose();
        Decisions?.Dispose();

        if (_app is not null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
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
    /// An Access Management call against its REST surface.
    /// </summary>
    /// <param name="route">
    /// The path under <c>/api/access-management</c>, such as "/groups" or
    /// "/groups/grp-x/members/user-y".
    /// </param>
    /// <param name="query">
    /// The context, and anything else the route takes as a query parameter. Build it with
    /// <see cref="Context"/>. Reads take no body at all.
    /// </param>
    public HttpRequestMessage AdminCall(
        HttpMethod method,
        string route,
        string query = "",
        object? body = null,
        string actor = "user-keti",
        string organizations = "org-a")
        => AdminRequest(
            method,
            "/api/access-management" + route + (query.Length > 0 ? "?" + query : string.Empty),
            actor,
            organizations,
            body is null ? null : Json(body));

    /// <summary>
    /// A product-scoped Access Management call.
    /// </summary>
    /// <param name="context">
    /// Which product and organization. The product is the route prefix and the organization is a
    /// query parameter: a caller chooses the product by choosing the route, and no request field
    /// can name a different one.
    /// </param>
    public HttpRequestMessage AdminCall(
        HttpMethod method,
        string route,
        ProductRoute context,
        object? body = null,
        string actor = "user-keti",
        string organizations = "org-a")
        => AdminRequest(
            method,
            "/api/access-management/" + context.ProductId + route +
            (context.Query.Length > 0 ? "?" + context.Query : string.Empty),
            actor,
            organizations,
            body is null ? null : Json(body));

    /// <summary>
    /// The product and organization an administrative call runs in.
    /// </summary>
    /// <remarks>
    /// The product used to be a query parameter alongside the organization. It is now the route
    /// prefix, so the two live in different halves of the URL.
    /// </remarks>
    public static ProductRoute Context(string productId, string organizationId, string? extra = null)
        => new(productId, $"organizationId={organizationId}" + (extra is null ? string.Empty : "&" + extra));

    /// <summary>Asks the decision endpoint over HTTP, exactly as a product gateway does.</summary>
    public async Task<DecisionAnswer> DecideAsync(
        string userId,
        string organizationId,
        string productId,
        string permissionKey,
        string? targetType = null,
        string? targetId = null)
    {
        object body = targetId is null
            ? new { userId, organizationId, productId, permissionKey }
            : new { userId, organizationId, productId, permissionKey, target = new { type = targetType, id = targetId } };

        var response = await Decisions.PostAsJsonAsync("/authz/decide", body);

        response.EnsureSuccessStatusCode();

        var root = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

        return new DecisionAnswer(
            root.GetProperty("allowed").GetBoolean(),
            root.GetProperty("reason").GetString()!,
            [.. root.GetProperty("via").EnumerateArray().Select(entry => entry.GetString()!)]);
    }

    public async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    public static JsonContent Json<T>(T value) => JsonContent.Create(value);

    // ---- host --------------------------------------------------------------------------------

    private static async Task<WebApplication> StartApplicationAsync()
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

                builder.Host.UseDefaultServiceProvider(options =>
                {
                    options.ValidateScopes = true;
                    options.ValidateOnBuild = true;
                });

                UseTestIdentity(builder.Services);
            });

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

/// <summary>One answer from the decision endpoint, as a product gateway would read it.</summary>
public sealed record DecisionAnswer(bool Allowed, string Reason, IReadOnlyList<string> Via);

/// <summary>Which product a call is addressed to, and what else travels in the query.</summary>
/// <param name="ProductId">Becomes the route prefix: <c>/api/access-management/{ProductId}/...</c>.</param>
public sealed record ProductRoute(string ProductId, string Query);
