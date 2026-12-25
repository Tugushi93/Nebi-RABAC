using Microsoft.Extensions.DependencyInjection;
using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.Platform.Core.Application.Integrations;
using Nebi.AccessManagement.Platform.Core.Application.Features.Audit.GetPlatformAudit;
using Nebi.AccessManagement.Platform.Core.Application.Features.Brands.CreateBrand;
using Nebi.AccessManagement.Platform.Core.Application.Features.Brands.GetBrands;
using Nebi.AccessManagement.Platform.Core.Application.Features.Brands.RenameBrand;
using Nebi.AccessManagement.Platform.Core.Application.Features.Brands.SetBrandStatus;
using Nebi.AccessManagement.Platform.Core.Application.Features.ProductBrands.DisableProductBrand;
using Nebi.AccessManagement.Platform.Core.Application.Features.ProductBrands.EnableProductBrand;
using Nebi.AccessManagement.Platform.Core.Application.Features.ProductBrands.GetProductBrands;
using Nebi.AccessManagement.Platform.Core.Application.Features.Context.GetAccessManagementContext;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationAdministrators.AssignOrganizationAdministrator;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationAdministrators.GetOrganizationAdministrators;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationAdministrators.RevokeOrganizationAdministrator;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationProducts.DisableOrganizationProduct;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationProducts.EnableOrganizationProduct;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationProducts.GetOrganizationProducts;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.CreateOrganization;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.GetAdministrableOrganizations;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.GetOrganization;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.GetOrganizations;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.RenameOrganization;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.SetOrganizationStatus;
using Nebi.AccessManagement.Platform.Core.Application.Features.Products.GetProduct;
using Nebi.AccessManagement.Platform.Core.Application.Features.Products.GetProducts;
using Nebi.AccessManagement.Platform.Core.Application.Features.RoleTemplates.GetRoleTemplate;
using Nebi.AccessManagement.Platform.Core.Application.Features.RoleTemplates.GetRoleTemplates;
using Nebi.AccessManagement.Platform.Core.Application.Features.RoleTemplates.SetRoleTemplatePermissions;

namespace Nebi.AccessManagement.Platform.Core;

/// <summary>
/// Registers the platform's use cases.
/// </summary>
/// <remarks>
/// Application only. The ports this assembly declares are implemented and registered by
/// Platform.Infrastructure; the controller by Platform.Presentation. Registration is explicit
/// and there is no assembly scan, so what exists is visible here rather than discovered at run
/// time.
/// </remarks>
public static class DependencyInjection
{
    public static IServiceCollection AddPlatformCore(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // The registry is built from whichever product modules the composition root registered.
        // No concrete product is named here: a deployment without a given product is a
        // composition choice, not a code change.
        services.AddSingleton<ProductIntegrationRegistry>();
        services.AddSingleton<ProductIntegrationStartupValidator>();

        services.AddScoped<PlatformGuard>();

        // Context: the frontend initialization read.
        services.AddScoped<GetAccessManagementContextHandler>();

        // Organizations
        services.AddScoped<GetAdministrableOrganizationsHandler>();
        services.AddScoped<GetOrganizationsHandler>();
        services.AddScoped<GetOrganizationHandler>();
        services.AddScoped<CreateOrganizationHandler>();
        services.AddScoped<RenameOrganizationHandler>();
        services.AddScoped<SetOrganizationStatusHandler>();

        // Product subscriptions of an organization
        services.AddScoped<GetOrganizationProductsHandler>();
        services.AddScoped<EnableOrganizationProductHandler>();
        services.AddScoped<DisableOrganizationProductHandler>();

        // Brands of an organization, and their availability per product
        services.AddScoped<GetBrandsHandler>();
        services.AddScoped<CreateBrandHandler>();
        services.AddScoped<RenameBrandHandler>();
        services.AddScoped<SetBrandStatusHandler>();
        services.AddScoped<GetProductBrandsHandler>();
        services.AddScoped<EnableProductBrandHandler>();
        services.AddScoped<DisableProductBrandHandler>();

        // Organization administrators
        services.AddScoped<GetOrganizationAdministratorsHandler>();
        services.AddScoped<AssignOrganizationAdministratorHandler>();
        services.AddScoped<RevokeOrganizationAdministratorHandler>();

        // The product catalogue
        services.AddScoped<GetProductsHandler>();
        services.AddScoped<GetProductHandler>();

        // The global Default Role catalogue
        services.AddScoped<GetRoleTemplatesHandler>();
        services.AddScoped<GetRoleTemplateHandler>();
        services.AddScoped<SetRoleTemplatePermissionsHandler>();

        // Audit across organizations
        services.AddScoped<GetPlatformAuditHandler>();

        return services;
    }
}
