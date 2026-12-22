using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Nebi.Api;

namespace Nebi.Api.IntegrationTests.Infrastructure;

/// <summary>
/// The application as a developer runs it: Development, with the Development Identity module
/// switched on and the real JWT bearer handler in place.
/// </summary>
/// <remarks>
/// <para>
/// This is the one environment in these suites with no test authentication scheme at all. A
/// request here carries an ordinary <c>Authorization: Bearer</c> header holding a token the
/// application itself issued, and the same handler that would validate a token from the identity
/// provider validates it. That is the only way to show that what <c>POST /dev/token</c> returns
/// is a real credential rather than a shortcut around one.
/// </para>
/// <para>
/// The environment name is Development on purpose: the module refuses to be registered anywhere
/// else, so a test of it has to be a test of the configuration that enables it.
/// </para>
/// </remarks>
public sealed class DevelopmentIdentityTestEnvironment : IAsyncLifetime
{
    /// <summary>Long enough for HMAC-SHA256, and obviously not a production secret.</summary>
    public const string SigningKey = "nebi-integration-test-signing-key-not-a-real-one";

    public const string Issuer = "https://localhost/nebi-test-identity";

    public const string Audience = "nebi.access-control";

    private WebApplication _app = null!;

    public HttpClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        _app = await StartApplicationAsync();

        Client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(AddressOf(_app))
        };
    }

    public async Task DisposeAsync()
    {
        Client?.Dispose();

        if (_app is not null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }

    private static async Task<WebApplication> StartApplicationAsync()
    {
        var app = NebiApiHost.Create(
            new WebApplicationOptions
            {
                ContentRootPath = Path.Combine(AppContext.BaseDirectory, "TestConfiguration"),
                EnvironmentName = Environments.Development,
                ApplicationName = typeof(NebiApiHost).Assembly.GetName().Name,

                // Authentication and the module flag arrive as command-line configuration,
                // because the host reads them while it composes itself — before the builder
                // callback runs. This is also how a developer supplies them.
                Args = Settings()
            },
            builder =>
            {
                builder.Logging.ClearProviders();

                builder.Host.UseDefaultServiceProvider(options =>
                {
                    options.ValidateScopes = true;
                    options.ValidateOnBuild = true;
                });
            });

        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        return app;
    }

    /// <summary>
    /// The settings the host reads as it composes itself, as command-line arguments.
    /// </summary>
    /// <param name="enableModule">
    /// Whether to switch the Development Identity module on. False is the case worth having:
    /// Development alone must not be enough to make the endpoints exist.
    /// </param>
    public static string[] Settings(bool enableModule = true)
    {
        // No Authority: in Development the signing key is the key source, exactly as it is on a
        // developer's machine.
        string[] settings =
        [
            $"--Authentication:DevelopmentSigningKey={SigningKey}",
            $"--Authentication:ValidIssuers:0={Issuer}",
            $"--Authentication:ValidAudiences:0={Audience}",
            "--Authentication:Authority=",
            "--Authentication:RequireHttpsMetadata=false"
        ];

        return enableModule
            ? [.. settings, "--DevelopmentIdentity:Enabled=true", "--DevelopmentIdentity:TokenLifetimeMinutes=15"]
            : settings;
    }

    private static string AddressOf(WebApplication app)
        => app.Services
            .GetRequiredService<IServer>()
            .Features
            .Get<IServerAddressesFeature>()!
            .Addresses
            .First();
}
