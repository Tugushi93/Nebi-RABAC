using ScopeKind = Nebi.AccessManagement.Core.Domain.Entities.ScopeKind;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.PublicContracts;
using Nebi.AccessManagement.HR.Core;
using Nebi.AccessManagement.HR.Core.Application.Abstractions;
using Nebi.AccessManagement.HR.Infrastructure;
using Nebi.AccessManagement.HR.Infrastructure.Seed;
using Nebi.AccessManagement.HR.Infrastructure.Integrations;
using Nebi.AccessManagement.Platform.Core;
using Nebi.AccessManagement.Platform.Core.Application.Integrations;
using Nebi.AccessManagement.Platform.Infrastructure;
using Nebi.AccessManagement.Platform.Infrastructure.Persistence;
using Nebi.Authorization;
using Nebi.Authorization.DataAccess;
using Nebi.Authorization.Features.Decide;

namespace Nebi.AccessManagement.HR.UnitTests.Fixtures;

/// <summary>
/// HR composed the way the host composes it: its own Core and Infrastructure, the platform
/// that owns the one configuration store, and the real Authorization engine.
/// </summary>
/// <remarks>
/// <para>
/// Nothing about access configuration or decisions is a test double. The administrative
/// authorizer runs the real engine against the real seed, so an unauthorised administrative call
/// is refused here for the same reason it would be in production rather than because a stub said
/// so, and every assertion about a decision is an assertion about what a configuration change
/// actually did.
/// </para>
/// <para>
/// No other product is referenced. Where a test needs another product to exist, the rows it
/// needs are seeded by <see cref="ForeignProducts"/>, which this test project owns: a product
/// isolation test should not depend on the source of the product it is being isolated from.
/// </para>
/// </remarks>
internal sealed class HrTestHost : IDisposable
{
    private readonly ServiceProvider _provider;

    public HrTestHost(AccessConfigurationTables? configuration = null)
    {
        var services = new ServiceCollection();

        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));

        services.AddPlatformCore();
        services.AddPlatformInfrastructure(
            new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ProxyAlignment:RoutableProducts:0"] = "hr",
                    ["ProxyAlignment:RoutableProducts:1"] = "crm"
                })
                .Build(),
            configuration ?? TestSeed.Default());

        services.AddHRCore();
        services.AddHRInfrastructure();

        services.AddNebiAuthorizationCore();
        services.AddAuthorizationInfrastructure();

        // What the host composition root does for HR: hand its reach declaration to the platform.
        services.AddSingleton<IProductScopeIntegration>(new ScopeIntegration(new HrScopeIntegration()));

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

    /// <summary>The context a HR administrative call runs as. There is no product argument: the product is HR.</summary>
    public static HrRequestContext Context(string organizationId = "org-a", string actorId = AccessManagerA)
        => new(actorId, organizationId, "test-correlation");

    /// <summary>Asks the real engine, the way a product gateway does.</summary>
    public AuthorizationDecisionResult Decide(
        string userId,
        string permissionKey,
        string organizationId = "org-a",
        string productId = "hr",
        string? target = null,
        string targetType = "Person")
        => _provider.GetRequiredService<IAuthorizationDecisionService>().Decide(new AuthorizationDecisionInput
        {
            UserId = userId,
            OrganizationId = organizationId,
            ProductId = productId,
            PermissionKey = permissionKey,
            TargetType = target is null ? null : targetType,
            TargetId = target
        });

    public void Dispose() => _provider.Dispose();

    private sealed class ScopeIntegration(HrScopeIntegration declaration) : IProductScopeIntegration
    {
        public string ProductId => declaration.ProductId;

        public IReadOnlySet<ScopeKind> SupportedScopeKinds => declaration.SupportedScopeKinds;
    }
}
