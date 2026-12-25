using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.Api;

namespace Nebi.Business.IntegrationTests.Fixtures;

/// <summary>
/// One whole Nebi.Api, started for one scenario and thrown away afterwards.
/// </summary>
/// <remarks>
/// <para>
/// Nothing is substituted. This is the real composition root — the real Access Management
/// module, the real authorization engine, the real in-memory store seeded from
/// <c>AccessConfigurationSeed</c>, the real JWT bearer handler, and a real Kestrel listening on a
/// loopback port. Scenarios speak to it over HTTP, exactly as a product gateway or an
/// administrator would, and tokens are minted by the Development Identity module and validated by
/// the same handler that would validate one from the identity provider.
/// </para>
/// <para>
/// <b>Isolation comes from the lifetime, not from cleanup.</b> The access configuration store is
/// in memory and belongs to the host, so a fresh host is a fresh seed. A scenario therefore
/// cannot see what another scenario wrote, cannot depend on ordering, and needs no teardown
/// script that could itself fail and leave the next scenario poisoned.
/// </para>
/// <para>
/// The environment is Development because that is the only one in which the Development Identity
/// module exists. The settings it needs arrive as command-line arguments, because the host reads
/// them while it composes itself — before any callback runs — which is also how a developer
/// supplies them.
/// </para>
/// </remarks>
public sealed class NebiApplication : IAsyncDisposable
{
    /// <summary>Long enough for HMAC-SHA256, and obviously not a production secret.</summary>
    private const string SigningKey = "nebi-business-scenario-signing-key-not-a-real-one";

    private const string Issuer = "https://localhost/nebi-business-scenarios";

    private const string Audience = "nebi.access-control";

    private readonly WebApplication _app;

    private NebiApplication(WebApplication app, Uri address)
    {
        _app = app;
        BaseAddress = address;
    }

    public Uri BaseAddress { get; }

    /// <summary>
    /// Starts one application.
    /// </summary>
    /// <param name="extraSettings">
    /// Additional command-line settings for this scenario only, such as the service credential
    /// the decision endpoint requires. They are appended to the defaults, so the later value
    /// wins where a key is repeated.
    /// </param>
    public static Task<NebiApplication> StartAsync(params string[] extraSettings)
        => StartAsync(initialConfiguration: null, extraSettings);

    /// <summary>
    /// Starts one application on a given access configuration instead of the seed.
    /// </summary>
    /// <param name="initialConfiguration">
    /// The tables the store starts from. Used by the state-transition scenarios, which capture
    /// the live configuration, change one account's status, and start again on the result —
    /// everything configured so far is carried across because it is in these tables.
    /// </param>
    public static async Task<NebiApplication> StartAsync(
        AccessConfigurationTables? initialConfiguration, params string[] extraSettings)
    {
        var app = NebiApiHost.Create(
            new WebApplicationOptions
            {
                ContentRootPath = Path.Combine(AppContext.BaseDirectory, "TestConfiguration"),
                EnvironmentName = Environments.Development,
                ApplicationName = typeof(NebiApiHost).Assembly.GetName().Name,
                Args =
                [
                    // No Authority: in Development the signing key is the key source, exactly as
                    // it is on a developer's machine.
                    $"--Authentication:DevelopmentSigningKey={SigningKey}",
                    $"--Authentication:ValidIssuers:0={Issuer}",
                    $"--Authentication:ValidAudiences:0={Audience}",
                    "--Authentication:Authority=",
                    "--Authentication:RequireHttpsMetadata=false",
                    "--DevelopmentIdentity:Enabled=true",
                    "--DevelopmentIdentity:TokenLifetimeMinutes=30",
                    .. extraSettings
                ]
            },
            builder =>
            {
                builder.Logging.ClearProviders();

                // A captive dependency should fail the scenario that provoked it rather than the
                // first person to run the application.
                builder.Host.UseDefaultServiceProvider(options =>
                {
                    options.ValidateScopes = true;
                    options.ValidateOnBuild = true;
                });
            },
            initialConfiguration);

        app.Urls.Add("http://127.0.0.1:0");

        await app.StartAsync();

        var address = app.Services
            .GetRequiredService<IServer>()
            .Features
            .Get<IServerAddressesFeature>()!
            .Addresses
            .First();

        return new NebiApplication(app, new Uri(address));
    }

    public HttpClient CreateClient() => new() { BaseAddress = BaseAddress };

    /// <summary>
    /// The access configuration as the running application holds it right now.
    /// </summary>
    /// <remarks>
    /// Read through <see cref="IAccessConfigurationReader"/>, the module's own public read
    /// contract — the same one the authorization engine uses. Nothing is reached into: the
    /// interface has no write surface, so this can only observe.
    /// </remarks>
    public AccessConfigurationTables CaptureConfiguration()
        => _app.Services.GetRequiredService<IAccessConfigurationReader>().GetCurrent().Tables;

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}
