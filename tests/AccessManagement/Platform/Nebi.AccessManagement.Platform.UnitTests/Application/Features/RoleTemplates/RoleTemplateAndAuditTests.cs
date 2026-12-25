using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.Platform.Core.Application.Features.Audit.GetPlatformAudit;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationProducts.EnableOrganizationProduct;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.CreateOrganization;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.RenameOrganization;
using Nebi.AccessManagement.Platform.Core.Application.Features.RoleTemplates.GetRoleTemplate;
using Nebi.AccessManagement.Platform.Core.Application.Features.RoleTemplates.GetRoleTemplates;
using Nebi.AccessManagement.Platform.Core.Application.Features.RoleTemplates.SetRoleTemplatePermissions;
using Nebi.AccessManagement.Platform.UnitTests.Fixtures;

namespace Nebi.AccessManagement.Platform.UnitTests.Application.Features.RoleTemplates;

/// <summary>The global Default Role catalogue and the cross-organization audit.</summary>
public class RoleTemplateAndAuditTests
{
    private const string Platform = PlatformTestHost.PlatformAdministrator;

    [Fact]
    public void Templates_are_listed_per_product_with_their_keys()
    {
        using var host = new PlatformTestHost();

        var all = host.Handler<GetRoleTemplatesHandler>().Handle(Platform, new GetRoleTemplatesQuery(null)).Value!;
        var alpha = host.Handler<GetRoleTemplatesHandler>().Handle(Platform, new GetRoleTemplatesQuery(TestProducts.Scoped)).Value!;

        Assert.Contains(all, template => template.TemplateRoleId == "tmpl-access-organization-administrator");
        var reader = Assert.Single(alpha);
        Assert.Equal(TestProducts.ScopedTemplate, reader.TemplateRoleId);
        Assert.Equal([TestProducts.ScopedPermission], reader.PermissionKeys);

        Assert.Equal(reader.TemplateRoleId, host.Handler<GetRoleTemplateHandler>().Handle(Platform, TestProducts.ScopedTemplate).Value!.TemplateRoleId);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<GetRoleTemplateHandler>().Handle(Platform, "tmpl-nope").ErrorCode);
    }

    [Fact]
    public void Editing_a_template_changes_what_the_next_organization_gets_and_nothing_an_existing_one_has()
    {
        using var host = new PlatformTestHost();

        Assert.True(host.Handler<SetRoleTemplatePermissionsHandler>()
            .Handle(Platform, TestProducts.StandardTemplate, new SetRoleTemplatePermissionsCommand([]), null).Succeeded);

        // org-a's provisioned copy is untouched; Nino still holds the key.
        Assert.True(host.Decide("user-nino", TestProducts.Standard, TestProducts.StandardPermission).Allowed);
        Assert.Equal([TestProducts.StandardPermission], host.Reader.GetCurrent().GetRolePermissions("role-a-beta-reader"));

        // A newly provisioned copy follows the edited template.
        Assert.True(host.Handler<CreateOrganizationHandler>().Handle(Platform, new CreateOrganizationCommand("Delta", "org-d"), null).Succeeded);
        Assert.True(host.Handler<EnableOrganizationProductHandler>().Handle(Platform, "org-d", TestProducts.Standard, null).Succeeded);
        var provisioned = host.Reader.GetCurrent().GetRolesOfOrganization("org-d").Single(role => role.TemplateRoleId == TestProducts.StandardTemplate);
        Assert.Empty(host.Reader.GetCurrent().GetRolePermissions(provisioned.RoleId));
    }

    [Fact]
    public void A_template_accepts_only_active_keys_of_its_own_product()
    {
        using var host = new PlatformTestHost();

        var foreign = host.Handler<SetRoleTemplatePermissionsHandler>().Handle(Platform, TestProducts.StandardTemplate, new SetRoleTemplatePermissionsCommand([TestProducts.ScopedPermission]), null);
        var unknown = host.Handler<SetRoleTemplatePermissionsHandler>().Handle(Platform, TestProducts.StandardTemplate, new SetRoleTemplatePermissionsCommand(["beta.nope"]), null);

        Assert.Equal(OperationErrorCodes.ValidationFailed, foreign.ErrorCode);
        Assert.Contains("belongs to product", foreign.Message);
        Assert.Equal(OperationErrorCodes.ValidationFailed, unknown.ErrorCode);
        Assert.Equal([TestProducts.StandardPermission], host.Reader.GetCurrent().GetRoleTemplatePermissions(TestProducts.StandardTemplate));
    }

    [Fact]
    public void Templates_need_platform_authority()
    {
        using var host = new PlatformTestHost();

        Assert.Equal(OperationErrorCodes.Forbidden, host.Handler<GetRoleTemplatesHandler>().Handle(PlatformTestHost.AccessManagerA, new GetRoleTemplatesQuery(null)).ErrorCode);
        Assert.Equal(OperationErrorCodes.Forbidden, host.Handler<SetRoleTemplatePermissionsHandler>().Handle(PlatformTestHost.AccessManagerA, TestProducts.StandardTemplate, new SetRoleTemplatePermissionsCommand([]), null).ErrorCode);
    }

    [Fact]
    public void Platform_changes_are_filed_under_the_organization_they_affect_and_the_access_product()
    {
        using var host = new PlatformTestHost();

        Assert.True(host.Handler<CreateOrganizationHandler>().Handle(Platform, new CreateOrganizationCommand("Delta", "org-d"), "corr-1").Succeeded);
        Assert.True(host.Handler<RenameOrganizationHandler>().Handle(Platform, "org-d", new RenameOrganizationCommand("Delta Group"), "corr-2").Succeeded);

        var audit = host.Handler<GetPlatformAuditHandler>().Handle(Platform, new GetPlatformAuditQuery("org-d", "access", null)).Value!;

        Assert.Equal(["organization.updated", "organization.created"], audit.Select(record => record.Action));
        Assert.All(audit, record => Assert.Equal(Platform, record.ActorId));
        Assert.All(audit, record => Assert.Equal("org-d", record.OrganizationId));
        Assert.Equal("corr-2", audit[0].CorrelationId);
    }

    [Fact]
    public void The_platform_audit_filters_by_organization_and_product_and_needs_platform_authority()
    {
        using var host = new PlatformTestHost();

        Assert.True(host.Handler<EnableOrganizationProductHandler>().Handle(Platform, "org-b", TestProducts.Scoped, null).Succeeded);

        var orgB = host.Handler<GetPlatformAuditHandler>().Handle(Platform, new GetPlatformAuditQuery("org-b", null, null)).Value!;
        var alpha = host.Handler<GetPlatformAuditHandler>().Handle(Platform, new GetPlatformAuditQuery(null, TestProducts.Scoped, null)).Value!;
        var everything = host.Handler<GetPlatformAuditHandler>().Handle(Platform, new GetPlatformAuditQuery(null, null, 1)).Value!;

        Assert.All(orgB, record => Assert.Equal("org-b", record.OrganizationId));
        Assert.All(alpha, record => Assert.Equal(TestProducts.Scoped, record.ProductId));
        Assert.Single(everything);
        Assert.Equal(OperationErrorCodes.Forbidden, host.Handler<GetPlatformAuditHandler>().Handle(PlatformTestHost.AccessManagerA, new GetPlatformAuditQuery(null, null, null)).ErrorCode);
    }
}
