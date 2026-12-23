using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nebi.AccessManagement.Core.Application;
using Nebi.AccessManagement.Core.PublicContracts;
using Nebi.AccessManagement.Core;
using Nebi.AccessManagement.Infrastructure.Seed;
using Nebi.AccessManagement.Infrastructure;
using Nebi.Authorization.DataAccess;
using Nebi.Authorization;

namespace Nebi.AccessManagement.UnitTests;

/// <summary>
/// Both modules composed the way the host composes them, over the real in-memory store.
/// </summary>
/// <remarks>
/// The administrative authorizer runs the real Authorization engine against the real seed, so an
/// unauthorised administrative call is refused here for the same reason it would be in
/// production rather than because a test double said so.
/// </remarks>
internal sealed class AccessManagementTestHost : IDisposable
{
    private readonly ServiceProvider _provider;

    public AccessManagementTestHost(AccessConfigurationTables? configuration = null)
    {
        var services = new ServiceCollection();

        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));

        services.AddAccessManagementCore();
        services.AddAccessManagementInfrastructure(
            new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ProxyAlignment:RoutableProducts:0"] = "hr",
                    ["ProxyAlignment:RoutableProducts:1"] = "crm"
                })
                .Build(),
            configuration ?? AccessConfigurationSeed.Create());

        services.AddNebiAuthorizationCore();
        services.AddAuthorizationInfrastructure();

        _provider = services.BuildServiceProvider();
    }

    /// <summary>Keti administers org-a. Vato administers org-b. Bidzina administers nothing.</summary>
    public const string AccessManagerA = "user-keti";

    public const string AccessManagerB = "user-vato";

    public const string NonAdministrator = "user-bidzina";

    /// <summary>The platform administrator. Administers any organization; holds no product permission.</summary>
    public const string PlatformAdministrator = "user-platform";

    public IAccessConfigurationReader Reader => _provider.GetRequiredService<IAccessConfigurationReader>();

    public T Handler<T>() where T : notnull => _provider.GetRequiredService<T>();

    public static AccessContext Context(
        string productId = "hr",
        string organizationId = "org-a",
        string actorId = AccessManagerA)
        => new(actorId, productId, organizationId, "test-correlation");

    public void Dispose() => _provider.Dispose();
}
