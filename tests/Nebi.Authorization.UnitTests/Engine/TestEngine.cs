using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nebi.AccessManagement.Core.PublicContracts;
using Nebi.AccessManagement.Infrastructure.Seed;
using Nebi.AccessManagement.Infrastructure;
using Nebi.Authorization.DataAccess;
using Nebi.Authorization.Features.Decide;

namespace Nebi.Authorization.UnitTests.Engine;

/// <summary>
/// The real engine, over the real store, reached through the real module registrations.
/// </summary>
/// <remarks>
/// There are no decision test doubles here. A stub would only prove that the stub returns what it
/// was told to. Composing the modules the way the host does also means these tests fail if the
/// cross-module read seam is wired wrongly, not just if the algorithm is.
/// </remarks>
internal static class TestEngine
{
    public static IAuthorizationDecisionService Create(AccessConfigurationTables? configuration = null)
        => Provider(configuration).GetRequiredService<IAuthorizationDecisionService>();

    public static ServiceProvider Provider(AccessConfigurationTables? configuration = null)
    {
        var services = new ServiceCollection();

        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));

        services.AddAccessManagementInfrastructure(
            new ConfigurationBuilder().Build(),
            configuration ?? AccessConfigurationSeed.Create());

        services.AddNebiAuthorizationCore();
        services.AddAuthorizationInfrastructure();

        return services.BuildServiceProvider();
    }
}
