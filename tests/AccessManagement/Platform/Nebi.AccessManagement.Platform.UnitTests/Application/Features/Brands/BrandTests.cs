using EntityStatus = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus;
using ScopeDimension = Nebi.AccessManagement.MockData.Domain.Entities.ScopeDimension;
using ScopeKind = Nebi.AccessManagement.MockData.Domain.Entities.ScopeKind;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.Brands.CreateBrand;
using Nebi.AccessManagement.Platform.Core.Application.Features.Brands.GetBrands;
using Nebi.AccessManagement.Platform.Core.Application.Features.Brands.RenameBrand;
using Nebi.AccessManagement.Platform.Core.Application.Features.Brands.SetBrandStatus;
using Nebi.AccessManagement.Platform.Core.Application.Features.ProductBrands.DisableProductBrand;
using Nebi.AccessManagement.Platform.Core.Application.Features.ProductBrands.EnableProductBrand;
using Nebi.AccessManagement.Platform.Core.Application.Features.ProductBrands.GetProductBrands;
using Nebi.AccessManagement.Platform.UnitTests.Fixtures;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;

namespace Nebi.AccessManagement.Platform.UnitTests.Application.Features.Brands;

/// <summary>
/// Brands are the platform's: created, renamed, switched on and off, and made available per
/// Scoped RBAC product. A product owns nothing of a brand but the scope rows that name it.
/// </summary>
/// <remarks>
/// The decisions below run the real engine over the real store, so "denies at once" is measured
/// and not assumed. The configuration adds one Brand-dimension permission to the scoped test
/// product and two reaches over it: one explicit row and one AllBrandsOfOrganization row.
/// </remarks>
public class BrandTests
{
    private const string Platform = PlatformTestHost.PlatformAdministrator;
    private const string OrganizationAdministrator = PlatformTestHost.AccessManagerA;
    private const string BrandPermission = "alpha.brand.read";
    private const string Explicit = "assignment-a-alpha-explicit";
    private const string Wildcard = "assignment-a-alpha-all";

    /// <summary>Nino reaches brand-a-1 by name; Giorgi reaches every brand of org-a.</summary>
    private static AccessConfigurationTables BrandConfiguration() => TestSeed.With(tables => tables with
    {
        Permissions = [.. tables.Permissions, new Permission(BrandPermission, TestProducts.Scoped, ScopeDimension.Brand, EntityStatus.Active)],
        RolePermissions = [.. tables.RolePermissions, new RolePermission("role-a-alpha-reader", BrandPermission)],
        OrganizationProductBrands =
        [
            .. tables.OrganizationProductBrands,
            new OrganizationProductBrand("org-a", TestProducts.Scoped, "brand-a-1", EntityStatus.Active),
            new OrganizationProductBrand("org-a", TestProducts.Scoped, "brand-a-2", EntityStatus.Active)
        ],
        Groups =
        [
            .. tables.Groups,
            new Group("grp-a-alpha-explicit", "Alpha explicit (A)", TestProducts.Scoped, "org-a"),
            new Group("grp-a-alpha-all", "Alpha all brands (A)", TestProducts.Scoped, "org-a")
        ],
        GroupMemberships =
        [
            .. tables.GroupMemberships,
            new GroupMembership("mem-nino-a", "grp-a-alpha-explicit"),
            new GroupMembership("mem-giorgi-a", "grp-a-alpha-all")
        ],
        Assignments =
        [
            .. tables.Assignments,
            new Assignment(Explicit, "org-a", "grp-a-alpha-explicit", "role-a-alpha-reader"),
            new Assignment(Wildcard, "org-a", "grp-a-alpha-all", "role-a-alpha-reader")
        ],
        AssignmentScopes =
        [
            .. tables.AssignmentScopes,
            new AssignmentScope("scope-a-alpha-explicit", Explicit, ScopeKind.Brand, "brand-a-1"),
            new AssignmentScope("scope-a-alpha-all", Wildcard, ScopeKind.AllBrandsOfOrganization, null)
        ]
    });

    private static AuthorizationDecisionResult DecideBrand(PlatformTestHost host, string userId, string brandId)
        => host.Handler<IAuthorizationDecisionService>().Decide(new AuthorizationDecisionInput
        {
            UserId = userId,
            OrganizationId = "org-a",
            ProductId = TestProducts.Scoped,
            PermissionKey = BrandPermission,
            TargetType = "Brand",
            TargetId = brandId
        });

    // ---- creating ------------------------------------------------------------------------------------------

    [Fact]
    public void The_platform_creates_a_brand_available_in_the_named_products_and_audits_it()
    {
        using var host = new PlatformTestHost();

        var result = host.Handler<CreateBrandHandler>().Handle(
            Platform, "org-a", new CreateBrandCommand("Nebi Pay", "brand-pay", [TestProducts.Scoped]), "corr-1");

        Assert.True(result.Succeeded, result.Message);
        Assert.Equal("brand-pay", result.Value!.BrandId);
        Assert.Equal("Active", result.Value.Status);
        Assert.Contains(result.Value.Products, product => product.ProductId == TestProducts.Scoped && product.Available);

        var view = host.Reader.GetCurrent();
        Assert.True(view.IsBrandAvailable("org-a", TestProducts.Scoped, "brand-pay"));
        Assert.Contains(view.AuditRecords, record => record.Action == "brand.created" && record.EntityId == "brand-pay" && record.ActorId == Platform && record.OrganizationId == "org-a");
    }

    [Fact]
    public void A_brand_created_with_no_product_exists_and_is_available_nowhere()
    {
        using var host = new PlatformTestHost();

        var result = host.Handler<CreateBrandHandler>().Handle(Platform, "org-a", new CreateBrandCommand("Nebi Pay"), null);

        Assert.True(result.Succeeded);
        Assert.All(result.Value!.Products, product => Assert.False(product.Available));
        Assert.False(host.Reader.GetCurrent().IsBrandAvailable("org-a", TestProducts.Scoped, result.Value.BrandId));
    }

    [Fact]
    public void Only_the_platform_tier_creates_brands()
    {
        using var host = new PlatformTestHost();

        var result = host.Handler<CreateBrandHandler>().Handle(OrganizationAdministrator, "org-a", new CreateBrandCommand("Shadow"), null);

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Forbidden, result.ErrorCode);
        Assert.DoesNotContain(host.Reader.GetCurrent().GetBrands("org-a"), brand => brand.Name == "Shadow");
    }

    [Fact]
    public void A_brand_name_is_unique_within_its_organization_only()
    {
        using var host = new PlatformTestHost();
        var handler = host.Handler<CreateBrandHandler>();

        Assert.True(handler.Handle(Platform, "org-a", new CreateBrandCommand("Nebi Pay"), null).Succeeded);

        var duplicate = handler.Handle(Platform, "org-a", new CreateBrandCommand("nebi pay"), null);
        Assert.Equal(OperationErrorCodes.Conflict, duplicate.ErrorCode);

        Assert.True(handler.Handle(Platform, "org-b", new CreateBrandCommand("Nebi Pay"), null).Succeeded);
    }

    [Theory]
    [InlineData("org-nowhere", TestProducts.Scoped, OperationErrorCodes.NotFound)]
    [InlineData("org-a", "nope", OperationErrorCodes.NotFound)]
    [InlineData("org-a", TestProducts.Standard, OperationErrorCodes.ValidationFailed)]
    [InlineData("org-b", TestProducts.Scoped, OperationErrorCodes.ValidationFailed)]
    public void A_brand_cannot_be_given_to_a_product_that_cannot_hold_it(string organizationId, string productId, string expected)
    {
        // A missing organization or product is not found; a Standard RBAC product evaluates no
        // Brand scope; a product the organization does not have cannot be given a brand.
        using var host = new PlatformTestHost();

        var result = host.Handler<CreateBrandHandler>().Handle(Platform, organizationId, new CreateBrandCommand("Nebi Pay", null, [productId]), null);

        Assert.False(result.Succeeded);
        Assert.Equal(expected, result.ErrorCode);
    }

    [Fact]
    public void A_brand_name_is_required_and_can_be_changed()
    {
        using var host = new PlatformTestHost();

        Assert.Equal(OperationErrorCodes.ValidationFailed, host.Handler<CreateBrandHandler>().Handle(Platform, "org-a", new CreateBrandCommand("   "), null).ErrorCode);

        var renamed = host.Handler<RenameBrandHandler>().Handle(Platform, "org-a", "brand-a-1", new RenameBrandCommand("Brand A one"), null);
        Assert.True(renamed.Succeeded);
        Assert.Equal("Brand A one", renamed.Value!.Name);
        Assert.Contains(host.Reader.GetCurrent().AuditRecords, record => record.Action == "brand.renamed" && record.EntityId == "brand-a-1");

        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<RenameBrandHandler>().Handle(Platform, "org-b", "brand-a-1", new RenameBrandCommand("Elsewhere"), null).ErrorCode);
    }

    // ---- availability per product ---------------------------------------------------------------------------

    [Fact]
    public void Making_a_brand_available_in_a_product_is_what_turns_it_into_a_reach()
    {
        // brand-a-2 is a brand of org-a and alpha was never given it: the wildcard does not reach it.
        using var host = new PlatformTestHost(TestSeed.With(tables => BrandConfiguration() with
        {
            OrganizationProductBrands = [.. BrandConfiguration().OrganizationProductBrands.Where(link => link.BrandId != "brand-a-2")]
        }));

        Assert.Equal(DecisionReasonCodes.TargetUnavailable, DecideBrand(host, "user-giorgi", "brand-a-2").Reason);

        var result = host.Handler<EnableProductBrandHandler>().Handle(Platform, "org-a", TestProducts.Scoped, "brand-a-2", null);

        Assert.True(result.Succeeded, result.Message);
        Assert.True(result.Value!.Available);
        Assert.True(DecideBrand(host, "user-giorgi", "brand-a-2").Allowed);
        Assert.Contains(host.Reader.GetCurrent().AuditRecords, record => record.Action == "organization.product.brand.enabled" && record.ProductId == TestProducts.Scoped);
    }

    [Fact]
    public void Withdrawing_a_brand_from_a_product_denies_at_once_and_revokes_its_explicit_rows_there()
    {
        using var host = new PlatformTestHost(BrandConfiguration());

        Assert.True(DecideBrand(host, "user-nino", "brand-a-1").Allowed);
        Assert.True(DecideBrand(host, "user-giorgi", "brand-a-1").Allowed);

        var result = host.Handler<DisableProductBrandHandler>().Handle(Platform, "org-a", TestProducts.Scoped, "brand-a-1", null);

        Assert.True(result.Succeeded, result.Message);
        Assert.False(result.Value!.Available);
        Assert.Equal("Active", result.Value.BrandStatus);

        Assert.Equal(DecisionReasonCodes.TargetUnavailable, DecideBrand(host, "user-nino", "brand-a-1").Reason);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, DecideBrand(host, "user-giorgi", "brand-a-1").Reason);
        Assert.True(DecideBrand(host, "user-giorgi", "brand-a-2").Allowed);

        var view = host.Reader.GetCurrent();
        Assert.Empty(view.GetAssignmentScopes(Explicit));
        Assert.Single(view.GetAssignmentScopes(Wildcard));
        Assert.Contains(view.AuditRecords, record => record.Action == "organization.product.brand.disabled");
    }

    [Fact]
    public void Giving_a_brand_back_restores_the_wildcard_and_not_the_revoked_rows()
    {
        using var host = new PlatformTestHost(BrandConfiguration());

        Assert.True(host.Handler<DisableProductBrandHandler>().Handle(Platform, "org-a", TestProducts.Scoped, "brand-a-1", null).Succeeded);
        Assert.True(host.Handler<EnableProductBrandHandler>().Handle(Platform, "org-a", TestProducts.Scoped, "brand-a-1", null).Succeeded);

        Assert.True(DecideBrand(host, "user-giorgi", "brand-a-1").Allowed);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, DecideBrand(host, "user-nino", "brand-a-1").Reason);
    }

    [Fact]
    public void A_brand_of_another_organization_cannot_be_given_to_a_product_here()
    {
        using var host = new PlatformTestHost();

        var result = host.Handler<EnableProductBrandHandler>().Handle(Platform, "org-a", TestProducts.Scoped, "brand-b-1", null);

        Assert.Equal(OperationErrorCodes.NotFound, result.ErrorCode);
    }

    [Fact]
    public void Withdrawing_a_brand_a_product_never_had_is_not_found_and_changes_nothing()
    {
        using var host = new PlatformTestHost();

        var result = host.Handler<DisableProductBrandHandler>().Handle(Platform, "org-a", TestProducts.Scoped, "brand-a-1", null);

        Assert.Equal(OperationErrorCodes.NotFound, result.ErrorCode);
        Assert.DoesNotContain(host.Reader.GetCurrent().AuditRecords, record => record.Action == "organization.product.brand.disabled");
    }

    [Fact]
    public void The_platform_reads_every_brand_of_the_organization_as_seen_from_one_product()
    {
        using var host = new PlatformTestHost(BrandConfiguration());

        var fromAlpha = host.Handler<GetProductBrandsHandler>().Handle(Platform, "org-a", TestProducts.Scoped);
        var fromBeta = host.Handler<GetProductBrandsHandler>().Handle(Platform, "org-a", TestProducts.Standard);

        Assert.True(fromAlpha.Succeeded);
        Assert.Equal(["brand-a-1", "brand-a-2"], fromAlpha.Value!.Select(brand => brand.BrandId));
        Assert.All(fromAlpha.Value!, brand => Assert.True(brand.Available));
        Assert.All(fromBeta.Value ?? [], brand => Assert.False(brand.Available));

        var all = host.Handler<GetBrandsHandler>().Handle(Platform, "org-a");
        Assert.Equal(["brand-a-1", "brand-a-2"], all.Value!.Select(brand => brand.BrandId));
        Assert.DoesNotContain(all.Value!, brand => brand.OrganizationId != "org-a");

        Assert.Equal(OperationErrorCodes.Forbidden, host.Handler<GetBrandsHandler>().Handle(OrganizationAdministrator, "org-a").ErrorCode);
    }

    // ---- switching a brand off and on --------------------------------------------------------------------------

    [Fact]
    public void Disabling_a_brand_denies_everywhere_at_once_and_revokes_every_explicit_row_naming_it()
    {
        using var host = new PlatformTestHost(BrandConfiguration());

        var result = host.Handler<SetBrandStatusHandler>().Handle(Platform, "org-a", "brand-a-1", new SetBrandStatusCommand(false), null);

        Assert.True(result.Succeeded, result.Message);
        Assert.Equal("Disabled", result.Value!.Status);
        Assert.All(result.Value.Products, product => Assert.False(product.Available));

        Assert.Equal(DecisionReasonCodes.TargetUnavailable, DecideBrand(host, "user-nino", "brand-a-1").Reason);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, DecideBrand(host, "user-giorgi", "brand-a-1").Reason);
        Assert.True(DecideBrand(host, "user-giorgi", "brand-a-2").Allowed);

        var view = host.Reader.GetCurrent();
        Assert.Empty(view.GetAssignmentScopes(Explicit));
        Assert.Single(view.GetAssignmentScopes(Wildcard));
        // The availability rows are kept: the brand comes back where it was, when it comes back.
        Assert.NotNull(view.FindOrganizationProductBrand("org-a", TestProducts.Scoped, "brand-a-1"));
        Assert.Contains(view.AuditRecords, record => record.Action == "brand.disabled" && record.EntityId == "brand-a-1");
    }

    [Fact]
    public void Enabling_a_brand_again_restores_the_wildcard_reach_only()
    {
        using var host = new PlatformTestHost(BrandConfiguration());
        var handler = host.Handler<SetBrandStatusHandler>();

        Assert.True(handler.Handle(Platform, "org-a", "brand-a-1", new SetBrandStatusCommand(false), null).Succeeded);

        var result = handler.Handle(Platform, "org-a", "brand-a-1", new SetBrandStatusCommand(true), null);

        Assert.True(result.Succeeded);
        Assert.Equal("Active", result.Value!.Status);
        Assert.True(DecideBrand(host, "user-giorgi", "brand-a-1").Allowed);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, DecideBrand(host, "user-nino", "brand-a-1").Reason);
        Assert.Contains(host.Reader.GetCurrent().AuditRecords, record => record.Action == "brand.enabled" && record.EntityId == "brand-a-1");
    }

    [Fact]
    public void Switching_a_brand_off_twice_changes_nothing_the_second_time()
    {
        using var host = new PlatformTestHost(BrandConfiguration());
        var handler = host.Handler<SetBrandStatusHandler>();

        Assert.True(handler.Handle(Platform, "org-a", "brand-a-1", new SetBrandStatusCommand(false), null).Succeeded);
        var before = host.Reader.GetCurrent().AuditRecords.Count;

        Assert.True(handler.Handle(Platform, "org-a", "brand-a-1", new SetBrandStatusCommand(false), null).Succeeded);

        Assert.Equal(before, host.Reader.GetCurrent().AuditRecords.Count);
    }

    [Fact]
    public void Only_the_platform_tier_switches_brands_and_their_availability()
    {
        using var host = new PlatformTestHost(BrandConfiguration());

        Assert.Equal(OperationErrorCodes.Forbidden, host.Handler<SetBrandStatusHandler>().Handle(OrganizationAdministrator, "org-a", "brand-a-1", new SetBrandStatusCommand(false), null).ErrorCode);
        Assert.Equal(OperationErrorCodes.Forbidden, host.Handler<DisableProductBrandHandler>().Handle(OrganizationAdministrator, "org-a", TestProducts.Scoped, "brand-a-1", null).ErrorCode);
        Assert.Equal(OperationErrorCodes.Forbidden, host.Handler<RenameBrandHandler>().Handle(OrganizationAdministrator, "org-a", "brand-a-1", new RenameBrandCommand("Mine"), null).ErrorCode);

        Assert.True(DecideBrand(host, "user-nino", "brand-a-1").Allowed);
        Assert.Equal("Upgaming GE", host.Reader.GetCurrent().FindBrand("brand-a-1")!.Name);
    }

    [Fact]
    public void A_brand_that_does_not_exist_here_is_not_found()
    {
        using var host = new PlatformTestHost();

        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<SetBrandStatusHandler>().Handle(Platform, "org-a", "brand-nowhere", new SetBrandStatusCommand(false), null).ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<SetBrandStatusHandler>().Handle(Platform, "org-a", "brand-b-1", new SetBrandStatusCommand(false), null).ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<GetProductBrandsHandler>().Handle(Platform, "org-nowhere", TestProducts.Scoped).ErrorCode);
    }
}
