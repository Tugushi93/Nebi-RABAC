using EntityStatus = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationProducts.DisableOrganizationProduct;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationProducts.EnableOrganizationProduct;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationProducts.GetOrganizationProducts;
using Nebi.AccessManagement.Platform.UnitTests.Fixtures;
using Nebi.Authorization.Common.Errors;

namespace Nebi.AccessManagement.Platform.UnitTests.Application.Features.OrganizationProducts;

/// <summary>Which products an organization may use, and what enabling one provisions.</summary>
public class OrganizationProductTests
{
    private const string Platform = PlatformTestHost.PlatformAdministrator;

    [Fact]
    public void Enabling_a_product_provisions_its_Default_roles_in_the_same_commit()
    {
        // Alpha is not enabled for org-b yet, and org-b has no Alpha roles.
        using var host = new PlatformTestHost();
        Assert.DoesNotContain(host.Reader.GetCurrent().GetRolesOfOrganization("org-b"), role => role.ProductId == TestProducts.Scoped);

        var result = host.Handler<EnableOrganizationProductHandler>().Handle(Platform, "org-b", TestProducts.Scoped, null);

        Assert.True(result.Succeeded);
        Assert.True(result.Value!.Available);
        Assert.Equal("Active", result.Value.Status);

        var view = host.Reader.GetCurrent();
        var provisioned = Assert.Single(view.GetRolesOfOrganization("org-b"), role => role.ProductId == TestProducts.Scoped);
        Assert.Equal(RoleType.Default, provisioned.RoleType);
        Assert.Equal(TestProducts.ScopedTemplate, provisioned.TemplateRoleId);
        Assert.Equal([TestProducts.ScopedPermission], view.GetRolePermissions(provisioned.RoleId));
        Assert.Contains(view.AuditRecords, record => record.Action == "organization.product.enabled" && record.OrganizationId == "org-b" && record.ProductId == TestProducts.Scoped);
    }

    [Fact]
    public void Enabling_twice_is_idempotent_and_does_not_duplicate_or_reset_roles()
    {
        using var host = new PlatformTestHost();

        Assert.True(host.Handler<EnableOrganizationProductHandler>().Handle(Platform, "org-b", TestProducts.Scoped, null).Succeeded);
        var roleId = host.Reader.GetCurrent().GetRolesOfOrganization("org-b").Single(role => role.ProductId == TestProducts.Scoped).RoleId;

        // The organization customises its copy; a second activation must leave that alone.
        var customised = host.Store.Commit(new CommitContext(Platform, TestProducts.Scoped, "org-b", null), draft =>
        {
            draft.RolePermissions.RemoveAll(link => link.RoleId == roleId);
            return MutationOutcome.Changed(new AuditEntry("test.customised", nameof(Role), roleId));
        });
        Assert.True(customised.Succeeded);

        Assert.True(host.Handler<EnableOrganizationProductHandler>().Handle(Platform, "org-b", TestProducts.Scoped, null).Succeeded);

        var view = host.Reader.GetCurrent();
        Assert.Single(view.GetRolesOfOrganization("org-b"), role => role.ProductId == TestProducts.Scoped);
        Assert.Empty(view.GetRolePermissions(roleId));
    }

    [Fact]
    public void Disabling_a_product_denies_access_at_once_and_deletes_nothing()
    {
        using var host = new PlatformTestHost();

        Assert.True(host.Decide("user-nino", TestProducts.Standard, TestProducts.StandardPermission).Allowed);

        var result = host.Handler<DisableOrganizationProductHandler>().Handle(Platform, "org-a", TestProducts.Standard, null);

        Assert.True(result.Succeeded);
        Assert.False(result.Value!.Available);
        Assert.Equal("Disabled", result.Value.Status);

        var denied = host.Decide("user-nino", TestProducts.Standard, TestProducts.StandardPermission);
        Assert.Equal(DecisionReasonCodes.ProductNotEnabledForOrganization, denied.Reason);

        var view = host.Reader.GetCurrent();
        Assert.NotNull(view.FindGroup("grp-a-beta-readers"));
        Assert.NotNull(view.FindAssignment("assignment-a-beta-reader"));
        Assert.NotNull(view.FindRole("role-a-beta-reader"));

        // Re-enabling restores exactly the access that was configured.
        Assert.True(host.Handler<EnableOrganizationProductHandler>().Handle(Platform, "org-a", TestProducts.Standard, null).Succeeded);
        Assert.True(host.Decide("user-nino", TestProducts.Standard, TestProducts.StandardPermission).Allowed);
    }

    [Fact]
    public void A_product_enabled_in_one_organization_is_unavailable_in_another()
    {
        using var host = new PlatformTestHost();

        var products = host.Handler<GetOrganizationProductsHandler>().Handle(Platform, "org-b").Value!;

        var alpha = products.Single(product => product.ProductId == TestProducts.Scoped);
        Assert.Equal("NotEnabled", alpha.Status);
        Assert.False(alpha.Available);
        Assert.True(products.Single(product => product.ProductId == TestProducts.Standard).Available);

        // The list is the whole catalogue, with this organization's status for each entry.
        Assert.Equal(host.Reader.GetCurrent().Products.Count, products.Count);
    }

    [Fact]
    public void A_globally_disabled_product_cannot_be_enabled_for_an_organization()
    {
        using var host = new PlatformTestHost(TestSeed.With(tables => tables with
        {
            Products = [.. tables.Products.Select(product => product.ProductId == TestProducts.Scoped ? product with { Status = EntityStatus.Disabled } : product)]
        }));

        var result = host.Handler<EnableOrganizationProductHandler>().Handle(Platform, "org-b", TestProducts.Scoped, null);

        Assert.Equal(OperationErrorCodes.ValidationFailed, result.ErrorCode);
        Assert.Contains("disabled platform-wide", result.Message);
        Assert.False(host.Reader.GetCurrent().IsProductEnabledForOrganization("org-b", TestProducts.Scoped));
    }

    [Fact]
    public void An_unknown_product_or_organization_is_not_found()
    {
        using var host = new PlatformTestHost();

        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<EnableOrganizationProductHandler>().Handle(Platform, "org-a", "nope", null).ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<EnableOrganizationProductHandler>().Handle(Platform, "org-nope", TestProducts.Scoped, null).ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<DisableOrganizationProductHandler>().Handle(Platform, "org-a", "nope", null).ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<GetOrganizationProductsHandler>().Handle(Platform, "org-nope").ErrorCode);
    }

    [Fact]
    public void The_access_product_cannot_be_disabled_for_an_organization()
    {
        // It carries the administrative permissions themselves. Disabling it would lock the
        // organization's administrators out with no way back.
        using var host = new PlatformTestHost();

        var result = host.Handler<DisableOrganizationProductHandler>().Handle(Platform, "org-a", "access", null);

        Assert.Equal(OperationErrorCodes.ValidationFailed, result.ErrorCode);
        Assert.True(host.Reader.GetCurrent().IsProductEnabledForOrganization("org-a", "access"));
    }

    [Fact]
    public void Only_platform_authority_may_change_product_availability()
    {
        using var host = new PlatformTestHost();

        foreach (var actor in new[] { PlatformTestHost.AccessManagerA, PlatformTestHost.NonAdministrator })
        {
            Assert.Equal(OperationErrorCodes.Forbidden, host.Handler<EnableOrganizationProductHandler>().Handle(actor, "org-b", TestProducts.Scoped, null).ErrorCode);
            Assert.Equal(OperationErrorCodes.Forbidden, host.Handler<DisableOrganizationProductHandler>().Handle(actor, "org-a", TestProducts.Standard, null).ErrorCode);
            Assert.Equal(OperationErrorCodes.Forbidden, host.Handler<GetOrganizationProductsHandler>().Handle(actor, "org-a").ErrorCode);
        }

        Assert.True(host.Decide("user-nino", TestProducts.Standard, TestProducts.StandardPermission).Allowed);
    }

    [Fact]
    public void Enabling_an_already_enabled_product_and_disabling_an_already_disabled_one_write_no_second_audit_record()
    {
        using var host = new PlatformTestHost();
        var enable = host.Handler<EnableOrganizationProductHandler>();
        var disable = host.Handler<DisableOrganizationProductHandler>();

        Assert.True(enable.Handle(Platform, "org-b", TestProducts.Scoped, null).Succeeded);
        Assert.True(enable.Handle(Platform, "org-b", TestProducts.Scoped, null).Succeeded);
        Assert.Single(host.Reader.GetCurrent().AuditRecords, record => record.Action == "organization.product.enabled" && record.OrganizationId == "org-b" && record.ProductId == TestProducts.Scoped);

        var first = disable.Handle(Platform, "org-b", TestProducts.Scoped, null);
        Assert.True(first.Succeeded);
        Assert.False(first.Value!.Available);
        var second = disable.Handle(Platform, "org-b", TestProducts.Scoped, null);
        Assert.True(second.Succeeded);
        Assert.False(second.Value!.Available);
        Assert.Equal("Disabled", second.Value.Status);

        var view = host.Reader.GetCurrent();
        Assert.Single(view.AuditRecords, record => record.Action == "organization.product.disabled" && record.OrganizationId == "org-b" && record.ProductId == TestProducts.Scoped);
        Assert.False(view.IsProductEnabledForOrganization("org-b", TestProducts.Scoped));
    }

    [Fact]
    public void Re_enabling_an_enabled_product_still_provisions_a_template_that_appeared_since_and_records_it()
    {
        using var host = new PlatformTestHost();
        var enable = host.Handler<EnableOrganizationProductHandler>();
        Assert.True(enable.Handle(Platform, "org-b", TestProducts.Scoped, null).Succeeded);

        // A new Default role template for the product appears after the activation.
        var added = host.Store.Commit(new CommitContext(Platform, TestProducts.Scoped, null, null), draft =>
        {
            draft.RoleTemplates.Add(new RoleTemplate("tmpl-" + TestProducts.Scoped + "-late", TestProducts.Scoped, "Late template"));
            return MutationOutcome.Changed(new AuditEntry("test.template.added", nameof(RoleTemplate), "late"));
        });
        Assert.True(added.Succeeded);

        Assert.True(enable.Handle(Platform, "org-b", TestProducts.Scoped, null).Succeeded);

        var view = host.Reader.GetCurrent();
        Assert.Equal(2, view.GetRolesOfOrganization("org-b").Count(role => role.ProductId == TestProducts.Scoped));
        Assert.Equal(2, view.AuditRecords.Count(record => record.Action == "organization.product.enabled" && record.OrganizationId == "org-b" && record.ProductId == TestProducts.Scoped));
    }
}
