using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nebi.Api;

namespace Nebi.Authorization.Proxy.IntegrationTests.Infrastructure;

/// <summary>
/// The whole chain inside one application: client → proxy pipeline → authorization decision →
/// and, on an Allow, the real YARP forwarder → a real destination product.
/// </summary>
/// <remarks>
/// <para>
/// Nothing about the decision is stubbed. The proxy reaches the Authorization module through the
/// in-process decision provider the host registers, the engine runs over the real seeded access
/// configuration, and the forwarder is YARP. The only substitution is the authentication scheme,
/// because minting JWTs would test the identity provider rather than the gate.
/// </para>
/// <para>
/// This runs alongside <see cref="ProxyTestFixture"/> rather than replacing it. The stubbed
/// fixture can produce a decision no configuration would ever produce, which is how the proxy's
/// own failure handling gets tested; this one proves the modules actually agree.
/// </para>
/// </remarks>
public sealed class EndToEndFixture : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public TestUpstream Upstream { get; private set; } = null!;

    public HttpClient Client => _client;

    /// <summary>The application base address, for calling the internal decision endpoint.</summary>
    public string ApplicationAddress { get; private set; } = string.Empty;

    /// <summary>The decision provider the host actually registered.</summary>
    public Nebi.Authorization.Proxy.IAuthorizationDecisionProvider DecisionProvider
        => _app.Services.CreateScope().ServiceProvider
            .GetRequiredService<Nebi.Authorization.Proxy.IAuthorizationDecisionProvider>();

    public async Task InitializeAsync()
    {
        Upstream = await TestUpstream.StartAsync();

        _app = NebiApiHost.Create(
            TestHostOptions.For(),
            builder =>
            {
                builder.Logging.ClearProviders();
                builder.Configuration.AddInMemoryCollection(TestHostOptions.Settings(Upstream.BaseAddress));

                TestHostOptions.ValidateContainer(builder.Host);
                TestHostOptions.UseTestIdentity(builder.Services);
            });

        _app.ValidateNebiConfiguration();

        _app.Urls.Clear();
        _app.Urls.Add("http://127.0.0.1:0");
        await _app.StartAsync();

        ApplicationAddress = TestHostOptions.AddressOf(_app);

        _client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(ApplicationAddress)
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
}
