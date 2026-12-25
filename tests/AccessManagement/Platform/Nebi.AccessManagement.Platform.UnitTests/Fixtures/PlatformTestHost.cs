using EntityStatus = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus;
using ScopeDimension = Nebi.AccessManagement.MockData.Domain.Entities.ScopeDimension;
using ScopeKind = Nebi.AccessManagement.MockData.Domain.Entities.ScopeKind;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core;
using Nebi.AccessManagement.Platform.Core.Application.Integrations;
using Nebi.AccessManagement.Platform.Infrastructure;
using Nebi.AccessManagement.Platform.Infrastructure.Persistence;
using Nebi.Authorization;
using Nebi.Authorization.DataAccess;
using Nebi.Authorization.Features.Decide;

namespace Nebi.AccessManagement.Platform.UnitTests.Fixtures;

/// <summary>
/// The platform composed the way the host composes it, over the real store and the real engine,
/// with products that exist only for these tests.
/// </summary>
/// <remarks>
/// <para>
/// The platform never names a product, and neither does this project: it references no product
/// assembly. The products below are declared here, as the rows and the registration contracts a
/// product module would contribute, so that organization-product, context and startup checks can
/// be exercised without depending on the source of any real product.
/// </para>
/// <para>
/// Nothing about configuration or decisions is a test double. The administrative authorizer runs
/// the real engine against the real platform seed.
/// </para>
/// </remarks>
internal sealed class PlatformTestHost : IDisposable
{
    private readonly ServiceProvider _provider;

    /// <param name="registerScopedProductIntegration">
    /// Whether the scoped test product's integration is registered, which is what a product module
    /// does for a Scoped RBAC product. Leaving it out is the misconfiguration the startup
    /// validator exists to catch.
    /// </param>
    public PlatformTestHost(
        AccessConfigurationTables? configuration = null,
        bool registerScopedProductIntegration = true,
        bool registerCatalogues = true)
    {
        var services = new ServiceCollection();

        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));

        services.AddPlatformCore();
        services.AddPlatformInfrastructure(
            new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ProxyAlignment:RoutableProducts:0"] = TestProducts.Scoped,
                    ["ProxyAlignment:RoutableProducts:1"] = TestProducts.Standard
                })
                .Build(),
            configuration ?? TestSeed.Default());

        services.AddNebiAuthorizationCore();
        services.AddAuthorizationInfrastructure();

        if (registerScopedProductIntegration)
        {
            services.AddSingleton<IProductScopeIntegration>(new ScopeIntegration(TestProducts.Scoped, Enum.GetValues<ScopeKind>().ToHashSet()));
        }

        if (registerCatalogues)
        {
            services.AddSingleton<IProductCatalogContribution>(TestProducts.ScopedCatalogue);
            services.AddSingleton<IProductCatalogContribution>(TestProducts.StandardCatalogue);
        }

        _provider = services.BuildServiceProvider();
    }

    /// <summary>Keti administers org-a. Vato administers org-b. Bidzina administers nothing.</summary>
    public const string AccessManagerA = "user-keti";

    public const string AccessManagerB = "user-vato";

    public const string NonAdministrator = "user-bidzina";

    public const string PlatformAdministrator = "user-platform";

    public IAccessConfigurationReader Reader => _provider.GetRequiredService<IAccessConfigurationReader>();

    public IAccessConfigurationStore Store => _provider.GetRequiredService<IAccessConfigurationStore>();

    public T Handler<T>() where T : notnull => _provider.GetRequiredService<T>();

    public AuthorizationDecisionResult Decide(string userId, string productId, string permissionKey, string organizationId = "org-a")
        => _provider.GetRequiredService<IAuthorizationDecisionService>().Decide(new AuthorizationDecisionInput
        {
            UserId = userId,
            OrganizationId = organizationId,
            ProductId = productId,
            PermissionKey = permissionKey
        });

    public void Dispose() => _provider.Dispose();

    private sealed class ScopeIntegration(string productId, IReadOnlySet<ScopeKind> kinds) : IProductScopeIntegration
    {
        public string ProductId => productId;

        public IReadOnlySet<ScopeKind> SupportedScopeKinds => kinds;
    }
}

/// <summary>Two products that exist only here: one Scoped RBAC, one Standard RBAC.</summary>
internal static class TestProducts
{
    public const string Scoped = "alpha";

    public const string Standard = "beta";

    public const string ScopedPermission = "alpha.record.read";

    public const string StandardPermission = "beta.item.read";

    public const string ScopedTemplate = "tmpl-alpha-reader";

    public const string StandardTemplate = "tmpl-beta-reader";

    public static IProductCatalogContribution ScopedCatalogue { get; } = new Catalogue(
        Scoped,
        [new ProductPermissionDefinition(ScopedPermission, ScopeDimension.None, EntityStatus.Active)],
        [new ProductRoleTemplateDefinition(ScopedTemplate, "Alpha Reader", [ScopedPermission])]);

    public static IProductCatalogContribution StandardCatalogue { get; } = new Catalogue(
        Standard,
        [new ProductPermissionDefinition(StandardPermission, ScopeDimension.None, EntityStatus.Active)],
        [new ProductRoleTemplateDefinition(StandardTemplate, "Beta Reader", [StandardPermission])]);

    /// <summary>The rows the two products would seed. Alpha is enabled for org-a only; Beta for both.</summary>
    public static AccessConfigurationTables Tables => new()
    {
        Products =
        [
            new Product(Scoped, "Alpha", AuthorizationMode.ScopedRbac, EntityStatus.Active),
            new Product(Standard, "Beta", AuthorizationMode.StandardRbac, EntityStatus.Active)
        ],
        Permissions =
        [
            new Permission(ScopedPermission, Scoped, ScopeDimension.None, EntityStatus.Active),
            new Permission(StandardPermission, Standard, ScopeDimension.None, EntityStatus.Active)
        ],
        RoleTemplates =
        [
            new RoleTemplate(ScopedTemplate, Scoped, "Alpha Reader"),
            new RoleTemplate(StandardTemplate, Standard, "Beta Reader")
        ],
        RoleTemplatePermissions =
        [
            new RoleTemplatePermission(ScopedTemplate, ScopedPermission),
            new RoleTemplatePermission(StandardTemplate, StandardPermission)
        ],
        OrganizationProducts =
        [
            new OrganizationProduct("org-a", Scoped, EntityStatus.Active),
            new OrganizationProduct("org-a", Standard, EntityStatus.Active),
            new OrganizationProduct("org-b", Standard, EntityStatus.Active)
        ],
        Roles =
        [
            new Role("role-a-alpha-reader", "Alpha Reader", Scoped, "org-a", RoleType.Default, ScopedTemplate),
            new Role("role-a-beta-reader", "Beta Reader", Standard, "org-a", RoleType.Default, StandardTemplate),
            new Role("role-b-beta-reader", "Beta Reader", Standard, "org-b", RoleType.Default, StandardTemplate)
        ],
        RolePermissions =
        [
            new RolePermission("role-a-alpha-reader", ScopedPermission),
            new RolePermission("role-a-beta-reader", StandardPermission),
            new RolePermission("role-b-beta-reader", StandardPermission)
        ],
        Groups =
        [
            new Group("grp-a-beta-readers", "Beta Readers (A)", Standard, "org-a")
        ],
        GroupMemberships =
        [
            new GroupMembership("mem-nino-a", "grp-a-beta-readers")
        ],
        Assignments =
        [
            new Assignment("assignment-a-beta-reader", "org-a", "grp-a-beta-readers", "role-a-beta-reader")
        ]
    };

    private sealed class Catalogue(
        string productId,
        IReadOnlyList<ProductPermissionDefinition> permissions,
        IReadOnlyList<ProductRoleTemplateDefinition> templates) : IProductCatalogContribution
    {
        public string ProductId => productId;

        public IReadOnlyList<ProductPermissionDefinition> Permissions => permissions;

        public IReadOnlyList<ProductRoleTemplateDefinition> RoleTemplates => templates;
    }
}

/// <summary>The platform seed plus the two test products.</summary>
internal static class TestSeed
{
    public static AccessConfigurationTables Default()
        => AccessConfigurationSeed.Compose([new Contribution(TestProducts.Tables)]);

    public static AccessConfigurationTables With(Func<AccessConfigurationTables, AccessConfigurationTables> change)
        => change(Default());

    private sealed class Contribution(AccessConfigurationTables tables) : IAccessConfigurationSeedContribution
    {
        public AccessConfigurationTables Tables { get; } = tables;
    }
}
