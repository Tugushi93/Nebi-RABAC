using Nebi.AccessManagement.Chat.Core.Domain;
using Nebi.AccessManagement.MockData.Development;
using Nebi.AccessManagement.Platform.Infrastructure.Persistence;
using Nebi.AccessManagement.Chat.Core.Domain.Catalog;
using Nebi.AccessManagement.Chat.Infrastructure.Seed;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.CRM.Core.Domain;
using Nebi.AccessManagement.CRM.Core.Domain.Catalog;
using Nebi.AccessManagement.CRM.Infrastructure.Seed;
using Nebi.AccessManagement.HR.Core.Domain;
using Nebi.AccessManagement.HR.Core.Domain.Catalog;
using Nebi.AccessManagement.HR.Infrastructure.Integrations;
using Nebi.AccessManagement.HR.Infrastructure.Seed;
using Nebi.AccessManagement.Platform.Core.Application.Integrations;
using Nebi.AccessManagement.Tikito.Core.Domain;
using Nebi.AccessManagement.Tikito.Core.Domain.Catalog;
using Nebi.AccessManagement.Tikito.Infrastructure.Integrations;
using Nebi.AccessManagement.Tikito.Infrastructure.Seed;

namespace Nebi.Api.Composition;

/// <summary>
/// Wires what each product declares about itself into the contracts the platform consumes.
/// </summary>
/// <remarks>
/// <para>
/// The platform owns the integration contracts, because the platform is the consumer: it is the
/// one that validates a product's catalogue at startup, composes the development seed and reports
/// a product's supported scope kinds in the administrative context. A product does not reference
/// the platform to satisfy them; it states its facts in its own types, and this file, in the one
/// assembly that references both sides, adapts one to the other.
/// </para>
/// <para>
/// That is what keeps a product buildable, and sellable, without the platform's source. The price
/// is this file: one short adapter per declaration, and one line per product below. A deployment
/// without a product deletes its lines here and its project references, and nothing else moves.
/// </para>
/// <para>
/// There is no scanning. Every product this deployment has is named, once, in
/// <see cref="AddProductIntegrations"/>.
/// </para>
/// </remarks>
internal static class ProductIntegrations
{
    /// <param name="configuration">
    /// Read for <c>Seed:Profile</c>: which development dataset each product contributes
    /// (<see cref="SeedProfile.Minimal"/> unless the host says <c>Extended</c>). The platform
    /// composes its own rows by the same value.
    /// </param>
    public static IServiceCollection AddProductIntegrations(this IServiceCollection services, IConfiguration? configuration = null)
    {
        var profile = SeedProfileOptions.Parse(configuration?[$"{SeedProfileOptions.SectionName}:{nameof(SeedProfileOptions.Profile)}"]);
        AccessConfigurationTables Seeded(AccessConfigurationTables minimal, AccessConfigurationTables extended)
            => profile == SeedProfile.Extended ? AccessConfigurationSeed.Merge(minimal, extended) : minimal;

        // HR: the one Scoped RBAC product, so the one with a reach to declare.
        services.AddSingleton<IProductScopeIntegration>(new ScopeIntegration(new HrScopeIntegration()));
        services.AddSingleton<IProductCatalogContribution>(new Catalogue(
            HrProduct.Id,
            HrPermissionCatalog.All.Select(permission => new ProductPermissionDefinition(
                permission.PermissionKey, permission.TargetDimension, permission.Status)),
            HrDefaultRoleTemplates.All.Select(template => new ProductRoleTemplateDefinition(
                template.TemplateRoleId, template.Name, template.PermissionKeys))));
        services.AddSingleton<IAccessConfigurationSeedContribution>(new Seed(Seeded(HrSeedData.Tables, HrExtendedSeedData.Tables)));

        // CRM: Standard RBAC. No scope integration, because it has nothing a reach could be
        // expressed over, and that absence is what the platform reads as "no scope here".
        services.AddSingleton<IProductCatalogContribution>(new Catalogue(
            CrmProduct.Id,
            CrmPermissionCatalog.All.Select(permission => new ProductPermissionDefinition(
                permission.PermissionKey, permission.TargetDimension, permission.Status)),
            CrmDefaultRoleTemplates.All.Select(template => new ProductRoleTemplateDefinition(
                template.TemplateRoleId, template.Name, template.PermissionKeys))));
        services.AddSingleton<IAccessConfigurationSeedContribution>(new Seed(Seeded(CrmSeedData.Tables, CrmExtendedSeedData.Tables)));

        // Chat: Standard RBAC, as CRM.
        services.AddSingleton<IProductCatalogContribution>(new Catalogue(
            ChatProduct.Id,
            ChatPermissionCatalog.All.Select(permission => new ProductPermissionDefinition(
                permission.PermissionKey, permission.TargetDimension, permission.Status)),
            ChatDefaultRoleTemplates.All.Select(template => new ProductRoleTemplateDefinition(
                template.TemplateRoleId, template.Name, template.PermissionKeys))));
        services.AddSingleton<IAccessConfigurationSeedContribution>(new Seed(Seeded(ChatSeedData.Tables, ChatExtendedSeedData.Tables)));

        // Tikito: Scoped RBAC over the Brand dimension, so it declares a reach of its own — brands
        // named one by one, or every brand of the organization.
        services.AddSingleton<IProductScopeIntegration>(new TikitoScopeIntegrationAdapter(new TikitoScopeIntegration()));
        services.AddSingleton<IProductCatalogContribution>(new Catalogue(
            TikitoProduct.Id,
            TikitoPermissionCatalog.All.Select(permission => new ProductPermissionDefinition(
                permission.PermissionKey, permission.TargetDimension, permission.Status)),
            TikitoDefaultRoleTemplates.All.Select(template => new ProductRoleTemplateDefinition(
                template.TemplateRoleId, template.Name, template.PermissionKeys))));
        services.AddSingleton<IAccessConfigurationSeedContribution>(new Seed(Seeded(TikitoSeedData.Tables, TikitoExtendedSeedData.Tables)));

        // Tikito: Scoped RBAC over the Brand dimension, so it declares a reach of its own — brands
        // named one by one, or every brand of the organization.
        services.AddSingleton<IProductScopeIntegration>(new TikitoScopeIntegrationAdapter(new TikitoScopeIntegration()));
        services.AddSingleton<IProductCatalogContribution>(new Catalogue(
            TikitoProduct.Id,
            TikitoPermissionCatalog.All.Select(permission => new ProductPermissionDefinition(
                permission.PermissionKey, permission.TargetDimension, permission.Status)),
            TikitoDefaultRoleTemplates.All.Select(template => new ProductRoleTemplateDefinition(
                template.TemplateRoleId, template.Name, template.PermissionKeys))));
        services.AddSingleton<IAccessConfigurationSeedContribution>(new Seed(TikitoSeedData.Tables));

        return services;
    }

    /// <summary>Tikito's declared reach, as the platform's scope integration.</summary>
    private sealed class TikitoScopeIntegrationAdapter(TikitoScopeIntegration declaration) : IProductScopeIntegration
    {
        public string ProductId => declaration.ProductId;

        public IReadOnlySet<ScopeKind> SupportedScopeKinds => declaration.SupportedScopeKinds;
    }

    /// <summary>HR's declared reach, as the platform's scope integration.</summary>
    private sealed class ScopeIntegration(HrScopeIntegration declaration) : IProductScopeIntegration
    {
        public string ProductId => declaration.ProductId;

        public IReadOnlySet<ScopeKind> SupportedScopeKinds => declaration.SupportedScopeKinds;
    }

    /// <summary>A product's permission keys and Default Role templates, as the platform's catalogue contribution.</summary>
    private sealed class Catalogue(
        string productId,
        IEnumerable<ProductPermissionDefinition> permissions,
        IEnumerable<ProductRoleTemplateDefinition> roleTemplates) : IProductCatalogContribution
    {
        public string ProductId { get; } = productId;

        public IReadOnlyList<ProductPermissionDefinition> Permissions { get; } = [.. permissions];

        public IReadOnlyList<ProductRoleTemplateDefinition> RoleTemplates { get; } = [.. roleTemplates];
    }

    /// <summary>A product's development seed rows, as the platform's seed contribution.</summary>
    private sealed class Seed(AccessConfigurationTables tables) : IAccessConfigurationSeedContribution
    {
        public AccessConfigurationTables Tables { get; } = tables;
    }
}
