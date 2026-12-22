using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Nebi.Api;

namespace Nebi.Authorization.Proxy.IntegrationTests.Infrastructure;

/// <summary>
/// The single application, on a real server, forwarding through real YARP to a real upstream,
/// with the authorization decision stubbed.
/// </summary>
/// <remarks>
/// <para>
/// The decision provider is replaced so these tests can produce outcomes no seeded configuration
/// would: an Unavailable, a denial with a specific reason, a decision that never arrives. That is
/// what makes the proxy's own failure handling testable, and it is why this fixture exists
/// alongside <see cref="EndToEndFixture"/>, which stubs nothing.
/// </para>
/// <para>
/// Everything else is what ships: the same composition root, the same pipeline, the same
/// forwarder. Only the authentication scheme and the decision provider are substituted.
/// </para>
/// </remarks>
public sealed class ProxyTestFixture : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public TestUpstream Upstream { get; private set; } = null!;

    public StubAuthorizationServiceClient Authorization { get; } = new();

    /// <summary>A client pointed at the application, with redirects disabled so a redirect fails a test.</summary>
    public HttpClient Client => _client;

    public async Task InitializeAsync()
    {
        Upstream = await TestUpstream.StartAsync();

        _app = NebiApiHost.Create(
            TestHostOptions.For(),
            builder =>
            {
                builder.Logging.ClearProviders();
                builder.Configuration.AddInMemoryCollection(TestHostOptions.Settings(Upstream.BaseAddress));

                builder.Services.RemoveAll<IAuthorizationDecisionProvider>();
                builder.Services.AddSingleton<IAuthorizationDecisionProvider>(Authorization);

                TestHostOptions.ValidateContainer(builder.Host);
                TestHostOptions.UseTestIdentity(builder.Services);
            });

        _app.ValidateNebiConfiguration();

        _app.Urls.Clear();
        _app.Urls.Add("http://127.0.0.1:0");

        await _app.StartAsync();

        _client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(TestHostOptions.AddressOf(_app))
        };
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();

        if (_app is not null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }

        if (Upstream is not null)
        {
            await Upstream.DisposeAsync();
        }
    }

    /// <summary>Builds a request already carrying a test identity and an organization selection.</summary>
    public static HttpRequestMessage Request(
        HttpMethod method,
        string path,
        string? user = "user-1",
        string? organizations = "org-a",
        string? selectedOrganization = "org-a",
        HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = content };

        if (user is not null)
        {
            request.Headers.Add(TestAuthenticationHandler.UserHeader, user);
        }

        if (organizations is not null)
        {
            request.Headers.Add(TestAuthenticationHandler.OrganizationsHeader, organizations);
        }

        if (selectedOrganization is not null)
        {
            request.Headers.Add("X-Nebi-Active-Organization", selectedOrganization);
        }

        return request;
    }
}

/// <summary>Shared host options for both fixtures.</summary>
internal static class TestHostOptions
{
    public static WebApplicationOptions For() => new()
    {
        ContentRootPath = Path.Combine(AppContext.BaseDirectory, "TestConfiguration"),
        EnvironmentName = "IntegrationTest",
        ApplicationName = typeof(NebiApiHost).Assembly.GetName().Name
    };

    /// <remarks>
    /// Not the Development environment, so no development signing key is permitted. An authority
    /// is configured because the host refuses to start without a way to validate a token, even
    /// though these tests substitute the scheme.
    /// </remarks>
    public static Dictionary<string, string?> Settings(string upstreamAddress) => new()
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
    };

    /// <summary>
    /// Validates the container the way the Development environment does.
    /// </summary>
    /// <remarks>
    /// A captive dependency -- a singleton holding something scoped -- only fails when the
    /// provider validates scopes, which is off by default outside Development. Turning it on here
    /// means the tests catch it instead of the first person to run the application.
    /// </remarks>
    public static void ValidateContainer(IHostBuilder host)
        => host.UseDefaultServiceProvider(options =>
        {
            options.ValidateScopes = true;
            options.ValidateOnBuild = true;
        });

    public static void UseTestIdentity(IServiceCollection services)
    {
        services
            .AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(
                TestAuthenticationHandler.SchemeName,
                _ => { });

        services.PostConfigure<AuthenticationOptions>(options =>
        {
            options.DefaultScheme = TestAuthenticationHandler.SchemeName;
            options.DefaultAuthenticateScheme = TestAuthenticationHandler.SchemeName;
            options.DefaultChallengeScheme = TestAuthenticationHandler.SchemeName;
        });
    }

    public static string AddressOf(WebApplication app)
        => app.Services
            .GetRequiredService<IServer>()
            .Features
            .Get<IServerAddressesFeature>()!
            .Addresses
            .First();
}
