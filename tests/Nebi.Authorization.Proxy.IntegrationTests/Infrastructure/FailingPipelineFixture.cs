using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nebi.Api;
using Nebi.Authorization.Proxy.Resolvers;
using Nebi.Authorization.Proxy.Routing;

namespace Nebi.Authorization.Proxy.IntegrationTests.Infrastructure;

/// <summary>
/// The application with a product resolver that can be told to throw.
/// </summary>
/// <remarks>
/// <para>
/// An unhandled failure inside the proxy pipeline is hard to produce honestly: the authorization
/// handler already catches everything and fails closed, which is the point of it. Substituting
/// the first resolver the gate calls puts a real exception on the real path, so what the host's
/// exception handling does with it can be observed rather than assumed.
/// </para>
/// </remarks>
public sealed class FailingPipelineFixture : IAsyncLifetime
{
    private WebApplication _app = null!;

    public TestUpstream Upstream { get; private set; } = null!;

    public HttpClient Client { get; private set; } = null!;

    /// <summary>Set to make the first step of the gate throw.</summary>
    public ThrowingProductResolver Resolver { get; } = new();

    public async Task InitializeAsync()
    {
        Upstream = await TestUpstream.StartAsync();

        _app = NebiApiHost.Create(
            TestHostOptions.For(),
            builder =>
            {
                builder.Logging.ClearProviders();
                builder.Configuration.AddInMemoryCollection(TestHostOptions.Settings(Upstream.BaseAddress));

                // The real resolver, wrapped. It behaves exactly as it does in production until a
                // test asks it to fail.
                builder.Services.RemoveAll<IProductResolver>();
                builder.Services.AddSingleton<IProductResolver>(provider =>
                {
                    Resolver.Inner = new ProductResolver(provider.GetRequiredService<ProductCatalog>());
                    return Resolver;
                });

                TestHostOptions.ValidateContainer(builder.Host);
                TestHostOptions.UseTestIdentity(builder.Services);
            });

        _app.ValidateNebiConfiguration();

        _app.Urls.Clear();
        _app.Urls.Add("http://127.0.0.1:0");

        await _app.StartAsync();

        Client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(TestHostOptions.AddressOf(_app))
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

        if (Upstream is not null)
        {
            await Upstream.DisposeAsync();
        }
    }



/// <summary>The real product resolver, with a switch that makes it fail the way nothing else can.</summary>
public sealed class ThrowingProductResolver : IProductResolver
{
    public IProductResolver Inner { get; set; } = null!;

    public bool ShouldThrow { get; set; }

    public ProductResolutionResult Resolve(HttpContext context)
    {
        if (ShouldThrow)
        {
            throw new InvalidOperationException(
                "Simulated failure inside the proxy pipeline. SECRET-UPSTREAM-DETAIL.");
        }

        return Inner.Resolve(context);
    }
}
}
