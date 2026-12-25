using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nebi.AccessManagement.Chat.Infrastructure.Seed;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.CRM.Infrastructure.Seed;
using Nebi.AccessManagement.HR.Infrastructure.Seed;
using Nebi.AccessManagement.Tikito.Infrastructure.Seed;
using Nebi.AccessManagement.Platform.Core.Application.Integrations;
using Nebi.AccessManagement.Platform.Infrastructure;
using Nebi.AccessManagement.Platform.Infrastructure.Persistence;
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

        // The platform's infrastructure owns the one store the engine reads.
        services.AddPlatformInfrastructure(new ConfigurationBuilder().Build(), configuration ?? Seed());

        services.AddNebiAuthorizationCore();
        services.AddAuthorizationInfrastructure();

        return services.BuildServiceProvider();
    }

    /// <summary>
    /// The development seed every product contributes to, composed the way the host composes it.
    /// </summary>
    public static AccessConfigurationTables Seed()
        => AccessConfigurationSeed.Compose(
        [
            new Contribution(HrSeedData.Tables),
            new Contribution(CrmSeedData.Tables),
            new Contribution(ChatSeedData.Tables),
            new Contribution(TikitoSeedData.Tables)
        ]);

    private sealed class Contribution(AccessConfigurationTables tables) : IAccessConfigurationSeedContribution
    {
        public AccessConfigurationTables Tables { get; } = tables;
    }
}
