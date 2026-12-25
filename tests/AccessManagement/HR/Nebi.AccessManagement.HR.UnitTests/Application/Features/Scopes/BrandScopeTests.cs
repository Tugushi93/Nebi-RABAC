using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.HR.Core.Application.Features.Scopes.ConfigureAssignmentScope;
using Nebi.AccessManagement.HR.Core.Application.Features.Scopes.RemoveAssignmentScope;
using Nebi.AccessManagement.HR.UnitTests.Fixtures;
using Nebi.Authorization.Common.Errors;

namespace Nebi.AccessManagement.HR.UnitTests.Application.Features.Scopes;

/// <summary>
/// The Brand dimension as HR uses it: hr.brand-report.read over the brands the platform has
/// given HR in the organization.
/// </summary>
/// <remarks>
/// A brand exists platform-wide and is made available to a product per organization. HR can
/// name a brand in a reach only while it is available to HR there, and a brand that stops being
/// available is unreachable at once through every row, the AllBrandsOfOrganization wildcard
/// included.
/// </remarks>
public class BrandScopeTests
{
    private const string Reporting = "assignment-a-hr-brand-reporting";

    private static Nebi.AccessManagement.MockData.PublicContracts.AccessConfigurationTables WithBrand(
        Nebi.AccessManagement.MockData.PublicContracts.AccessConfigurationTables tables,
        string brandId,
        string organizationId,
        bool availableToHr,
        EntityStatus status = EntityStatus.Active)
        => tables with
        {
            Brands = [.. tables.Brands, new Brand(brandId, organizationId, brandId, status)],
            OrganizationProductBrands = availableToHr
                ? [.. tables.OrganizationProductBrands, new OrganizationProductBrand(organizationId, "hr", brandId, EntityStatus.Active)]
                : tables.OrganizationProductBrands
        };

    [Fact]
    public void An_explicit_brand_row_reaches_that_brand_and_no_other()
    {
        // Nino's brand reporting assignment is seeded with brand-a-1.
        using var host = new HrTestHost();

        Assert.True(host.Decide("user-nino", "hr.brand-report.read", target: "brand-a-1", targetType: "Brand").Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, host.Decide("user-nino", "hr.brand-report.read", target: "brand-a-2", targetType: "Brand").Reason);
    }

    [Fact]
    public void Two_explicit_rows_reach_two_brands_and_still_not_a_third()
    {
        using var host = new HrTestHost(TestSeed.With(tables => WithBrand(tables, "brand-a-3", "org-a", availableToHr: true)));

        Assert.True(host.Handler<ConfigureAssignmentScopeHandler>().Handle(
            HrTestHost.Context(), Reporting,
            new ConfigureAssignmentScopeCommand([new ScopeRowRequest("Brand", "brand-a-1"), new ScopeRowRequest("Brand", "brand-a-2")])).Succeeded);

        Assert.True(host.Decide("user-nino", "hr.brand-report.read", target: "brand-a-1", targetType: "Brand").Allowed);
        Assert.True(host.Decide("user-nino", "hr.brand-report.read", target: "brand-a-2", targetType: "Brand").Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, host.Decide("user-nino", "hr.brand-report.read", target: "brand-a-3", targetType: "Brand").Reason);
    }

    [Fact]
    public void A_new_brand_does_not_expand_an_explicit_brand_assignment()
    {
        // The reach says brand-a-1. A brand that did not exist when it was configured — even one
        // the platform gave to HR at once — is not in it.
        using var host = new HrTestHost(TestSeed.With(tables => WithBrand(tables, "brand-a-new", "org-a", availableToHr: true)));

        Assert.True(host.Decide("user-nino", "hr.brand-report.read", target: "brand-a-1", targetType: "Brand").Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, host.Decide("user-nino", "hr.brand-report.read", target: "brand-a-new", targetType: "Brand").Reason);
    }

    [Fact]
    public void AllBrandsOfOrganization_reaches_every_brand_HR_has_in_the_organization_including_new_ones()
    {
        // Mariam's org-b reporting assignment is seeded with AllBrandsOfOrganization. That is
        // deliberately the opposite policy from an explicit row, and the two are kept apart.
        using var host = new HrTestHost(TestSeed.With(tables => WithBrand(tables, "brand-b-new", "org-b", availableToHr: true)));

        Assert.True(host.Decide("user-mariam", "hr.brand-report.read", organizationId: "org-b", target: "brand-b-1", targetType: "Brand").Allowed);
        Assert.True(host.Decide("user-mariam", "hr.brand-report.read", organizationId: "org-b", target: "brand-b-new", targetType: "Brand").Allowed);
    }

    [Fact]
    public void A_brand_the_platform_did_not_give_HR_is_unavailable_even_through_AllBrandsOfOrganization()
    {
        // The brand exists in org-b and is active; nobody gave it to HR there. The wildcard is over
        // the brands HR has, not over the brands the organization has.
        using var host = new HrTestHost(TestSeed.With(tables => WithBrand(tables, "brand-b-other", "org-b", availableToHr: false)));

        var result = host.Decide("user-mariam", "hr.brand-report.read", organizationId: "org-b", target: "brand-b-other", targetType: "Brand");

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, result.Reason);
    }

    [Fact]
    public void A_disabled_brand_is_unavailable_through_an_explicit_row()
    {
        using var host = new HrTestHost(TestSeed.With(tables => tables with
        {
            Brands = [.. tables.Brands.Select(brand => brand.BrandId == "brand-a-1" ? brand with { Status = EntityStatus.Disabled } : brand)]
        }));

        var result = host.Decide("user-nino", "hr.brand-report.read", target: "brand-a-1", targetType: "Brand");

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.TargetUnavailable, result.Reason);
    }

    [Fact]
    public void A_brand_switched_off_for_HR_is_unavailable_in_HR_only()
    {
        using var host = new HrTestHost(TestSeed.With(tables => tables with
        {
            OrganizationProductBrands = [.. tables.OrganizationProductBrands.Select(link =>
                link.ProductId == "hr" && link.BrandId == "brand-a-1" ? link with { Status = EntityStatus.Disabled } : link)]
        }));

        Assert.Equal(DecisionReasonCodes.TargetUnavailable, host.Decide("user-nino", "hr.brand-report.read", target: "brand-a-1", targetType: "Brand").Reason);

        // Configuring a reach on it is refused too: a row that grants nothing today must not be stored.
        var configured = host.Handler<ConfigureAssignmentScopeHandler>().Handle(
            HrTestHost.Context(), Reporting, new ConfigureAssignmentScopeCommand([new ScopeRowRequest("Brand", "brand-a-1")]));

        Assert.False(configured.Succeeded);
        Assert.Contains("not available", configured.Message);
    }

    [Fact]
    public void A_brand_of_another_organization_is_outside_every_reach()
    {
        using var host = new HrTestHost();

        Assert.True(host.Handler<ConfigureAssignmentScopeHandler>().Handle(
            HrTestHost.Context(), Reporting, new ConfigureAssignmentScopeCommand([new ScopeRowRequest("AllBrandsOfOrganization")])).Succeeded);

        Assert.True(host.Decide("user-nino", "hr.brand-report.read", target: "brand-a-2", targetType: "Brand").Allowed);
        Assert.False(host.Decide("user-nino", "hr.brand-report.read", target: "brand-b-1", targetType: "Brand").Allowed);
    }

    [Fact]
    public void An_explicit_row_naming_a_brand_of_another_organization_is_refused()
    {
        using var host = new HrTestHost();

        var result = host.Handler<ConfigureAssignmentScopeHandler>().Handle(
            HrTestHost.Context(), Reporting, new ConfigureAssignmentScopeCommand([new ScopeRowRequest("Brand", "brand-b-1")]));

        Assert.False(result.Succeeded);
        Assert.True(host.Decide("user-nino", "hr.brand-report.read", target: "brand-a-1", targetType: "Brand").Allowed);
    }

    [Fact]
    public void Removing_the_brand_reach_removes_the_access_and_leaves_the_person_reach_alone()
    {
        using var host = new HrTestHost();

        Assert.True(host.Handler<RemoveAssignmentScopeHandler>().Handle(HrTestHost.Context(), Reporting).Succeeded);

        Assert.Equal(DecisionReasonCodes.NoScopeRow, host.Decide("user-nino", "hr.brand-report.read", target: "brand-a-1", targetType: "Brand").Reason);
        Assert.True(host.Decide("user-nino", "hr.employee.update", target: "emp-a-finance-1").Allowed);
    }

    [Fact]
    public void A_brand_key_and_a_person_key_do_not_share_a_reach_even_on_the_same_group()
    {
        // The same group holds both assignments. The person reach is Finance; the brand reach is
        // brand-a-1. Neither answers for the other dimension.
        using var host = new HrTestHost();

        Assert.False(host.Decide("user-nino", "hr.employee.update", target: "brand-a-1", targetType: "Brand").Allowed);
        Assert.False(host.Decide("user-nino", "hr.brand-report.read", target: "emp-a-finance-1").Allowed);
    }

    [Fact]
    public void Disabling_the_product_for_the_organization_invalidates_brand_access()
    {
        using var host = new HrTestHost(TestSeed.WithoutProductIn("org-a"));

        Assert.Equal(DecisionReasonCodes.ProductNotEnabledForOrganization, host.Decide("user-nino", "hr.brand-report.read", target: "brand-a-1", targetType: "Brand").Reason);
    }
}
