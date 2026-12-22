using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Nebi.Api;
using Nebi.Api.IntegrationTests.Infrastructure;

namespace Nebi.Api.IntegrationTests.Scenarios;

/// <summary>
/// Where the Development Identity module exists, and where it must not.
/// </summary>
/// <remarks>
/// Two separate guards, because each covers what the other misses. The environment check keeps
/// the module out of anything that is not Development. The explicit flag keeps it out of a host
/// that is Development only because nobody set the variable. A test of the first that passed
/// because of the second would be no test at all, so they are asserted apart.
/// </remarks>
public class DevelopmentIdentityGatingTests : IAsyncLifetime
{
    private readonly NebiApiTestEnvironment _environment = new();

    public Task InitializeAsync() => _environment.InitializeAsync();

    public Task DisposeAsync() => _environment.DisposeAsync();

    [Theory]
    [InlineData("/dev/users")]
    [InlineData("/dev/token")]
    public async Task The_endpoints_do_not_exist_outside_Development(string path)
    {
        // This environment is IntegrationTest, which is the point: the routes are not refused,
        // they are absent.
        var get = await _environment.Proxy.GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);

        var post = await _environment.Proxy.PostAsJsonAsync(path, new { userId = "user-nino" });

        Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
    }

    [Theory]
    [InlineData("/dev/users")]
    [InlineData("/dev/token")]
    public async Task The_endpoints_do_not_exist_in_Development_until_they_are_switched_on(string path)
    {
        await using var app = await StartDevelopmentWithoutTheModuleAsync();

        using var client = new HttpClient { BaseAddress = new Uri(AddressOf(app)) };

        var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        await app.StopAsync();
    }

    [Fact]
    public void Switching_the_module_on_outside_Development_refuses_to_start()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => NebiApiHost.Create(
            new WebApplicationOptions
            {
                ContentRootPath = Path.Combine(AppContext.BaseDirectory, "TestConfiguration"),
                EnvironmentName = Environments.Production,
                ApplicationName = typeof(NebiApiHost).Assembly.GetName().Name,
                Args = ["--DevelopmentIdentity:Enabled=true"]
            },
            builder => builder.Logging.ClearProviders()));

        Assert.Contains("DevelopmentIdentity:Enabled", failure.Message);
        Assert.Contains("Development only", failure.Message);
    }

    /// <summary>A Development host with the flag left alone, which is its default.</summary>
    private static async Task<WebApplication> StartDevelopmentWithoutTheModuleAsync()
    {
        var app = NebiApiHost.Create(
            new WebApplicationOptions
            {
                ContentRootPath = Path.Combine(AppContext.BaseDirectory, "TestConfiguration"),
                EnvironmentName = Environments.Development,
                ApplicationName = typeof(NebiApiHost).Assembly.GetName().Name,

                // Development, a development signing key, and the flag left alone.
                Args = DevelopmentIdentityTestEnvironment.Settings(enableModule: false)
            },
            builder => builder.Logging.ClearProviders());

        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();

        return app;
    }

    private static string AddressOf(WebApplication app)
        => app.Services
            .GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>()
            .Features
            .Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()!
            .Addresses
            .First();
}
