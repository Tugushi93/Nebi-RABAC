using EntityStatus = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.CreateOrganization;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.GetAdministrableOrganizations;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.GetOrganization;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.GetOrganizations;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.RenameOrganization;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.SetOrganizationStatus;
using Nebi.AccessManagement.Platform.UnitTests.Fixtures;
using Nebi.Authorization.Common.Errors;

namespace Nebi.AccessManagement.Platform.UnitTests.Application.Features.Organizations;

/// <summary>Organization onboarding and lifecycle. Platform authority only.</summary>
public class OrganizationTests
{
    [Fact]
    public void Creating_an_organization_makes_it_administrable_in_the_same_commit()
    {
        using var host = new PlatformTestHost();

        var result = host.Handler<CreateOrganizationHandler>()
            .Handle(PlatformTestHost.PlatformAdministrator, new CreateOrganizationCommand("Nebi Delta", "org-d"), "corr");

        Assert.True(result.Succeeded);
        Assert.Equal("org-d", result.Value!.OrganizationId);
        Assert.Equal("Active", result.Value.Status);
        Assert.Contains("access", result.Value.EnabledProductIds);
        Assert.Empty(result.Value.AdministratorUserIds);

        // The access product's Default roles were provisioned, so an administrator can be appointed.
        var view = host.Reader.GetCurrent();
        Assert.True(view.IsProductEnabledForOrganization("org-d", "access"));
        Assert.Contains(view.GetRolesOfOrganization("org-d"), role => role.TemplateRoleId == "tmpl-access-organization-administrator");
        Assert.Contains(view.AuditRecords, record => record.Action == "organization.created" && record.OrganizationId == "org-d" && record.ProductId == "access");
    }

    [Fact]
    public void An_organization_identifier_is_generated_when_none_is_given_and_a_name_is_required()
    {
        using var host = new PlatformTestHost();

        var generated = host.Handler<CreateOrganizationHandler>().Handle(PlatformTestHost.PlatformAdministrator, new CreateOrganizationCommand("Generated"), null);
        var nameless = host.Handler<CreateOrganizationHandler>().Handle(PlatformTestHost.PlatformAdministrator, new CreateOrganizationCommand(" "), null);

        Assert.True(generated.Succeeded);
        Assert.StartsWith("org-", generated.Value!.OrganizationId);
        Assert.Equal(OperationErrorCodes.ValidationFailed, nameless.ErrorCode);
    }

    [Fact]
    public void A_duplicate_organization_is_refused_and_changes_nothing()
    {
        using var host = new PlatformTestHost();
        var before = host.Reader.GetCurrent();

        var result = host.Handler<CreateOrganizationHandler>().Handle(PlatformTestHost.PlatformAdministrator, new CreateOrganizationCommand("Again", "org-a"), null);

        Assert.Equal(OperationErrorCodes.Conflict, result.ErrorCode);
        Assert.Same(before, host.Reader.GetCurrent());
    }

    [Fact]
    public void Only_platform_authority_may_create_rename_or_switch_an_organization()
    {
        // Keti administers org-a; that is not platform authority. Bidzina has nothing.
        using var host = new PlatformTestHost();

        foreach (var actor in new[] { PlatformTestHost.AccessManagerA, PlatformTestHost.NonAdministrator })
        {
            Assert.Equal(OperationErrorCodes.Forbidden, host.Handler<CreateOrganizationHandler>().Handle(actor, new CreateOrganizationCommand("X", "org-x"), null).ErrorCode);
            Assert.Equal(OperationErrorCodes.Forbidden, host.Handler<RenameOrganizationHandler>().Handle(actor, "org-a", new RenameOrganizationCommand("X"), null).ErrorCode);
            Assert.Equal(OperationErrorCodes.Forbidden, host.Handler<SetOrganizationStatusHandler>().Handle(actor, "org-a", new SetOrganizationStatusCommand(false), null).ErrorCode);
            Assert.Equal(OperationErrorCodes.Forbidden, host.Handler<GetOrganizationsHandler>().Handle(actor).ErrorCode);
        }

        Assert.Equal(OperationErrorCodes.Unauthenticated, host.Handler<GetOrganizationsHandler>().Handle("").ErrorCode);
        Assert.Null(host.Reader.GetCurrent().FindOrganization("org-x"));
        Assert.Equal("Nebi Georgia", host.Reader.GetCurrent().FindOrganization("org-a")!.Name);
    }

    [Fact]
    public void Renaming_changes_the_name_and_nothing_about_access()
    {
        using var host = new PlatformTestHost();

        Assert.True(host.Decide("user-nino", TestProducts.Standard, TestProducts.StandardPermission).Allowed);

        var result = host.Handler<RenameOrganizationHandler>().Handle(PlatformTestHost.PlatformAdministrator, "org-a", new RenameOrganizationCommand("Nebi Georgia Group"), null);

        Assert.True(result.Succeeded);
        Assert.Equal("Nebi Georgia Group", result.Value!.Name);
        Assert.True(host.Decide("user-nino", TestProducts.Standard, TestProducts.StandardPermission).Allowed);
        Assert.Contains(host.Reader.GetCurrent().AuditRecords, record => record.Action == "organization.updated" && record.PreviousValue == "Nebi Georgia" && record.NewValue == "Nebi Georgia Group");
    }

    [Fact]
    public void Disabling_an_organization_denies_every_decision_in_it_and_reactivating_restores_them()
    {
        using var host = new PlatformTestHost();
        var platform = PlatformTestHost.PlatformAdministrator;

        Assert.True(host.Decide("user-nino", TestProducts.Standard, TestProducts.StandardPermission).Allowed);

        Assert.True(host.Handler<SetOrganizationStatusHandler>().Handle(platform, "org-a", new SetOrganizationStatusCommand(false), null).Succeeded);

        var denied = host.Decide("user-nino", TestProducts.Standard, TestProducts.StandardPermission);
        Assert.False(denied.Allowed);
        Assert.Equal(DecisionReasonCodes.OrganizationDisabled, denied.Reason);
        Assert.Equal("Disabled", host.Handler<GetOrganizationHandler>().Handle(platform, "org-a").Value!.Status);

        // Nothing was deleted, so reactivation restores exactly what was configured.
        Assert.True(host.Handler<SetOrganizationStatusHandler>().Handle(platform, "org-a", new SetOrganizationStatusCommand(true), null).Succeeded);
        Assert.True(host.Decide("user-nino", TestProducts.Standard, TestProducts.StandardPermission).Allowed);

        var actions = host.Reader.GetCurrent().AuditRecords.Where(record => record.EntityId == "org-a").Select(record => record.Action).ToArray();
        Assert.Equal(["organization.disabled", "organization.enabled"], actions);
    }

    [Fact]
    public void An_unknown_organization_is_not_found()
    {
        using var host = new PlatformTestHost();
        var platform = PlatformTestHost.PlatformAdministrator;

        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<GetOrganizationHandler>().Handle(platform, "org-nope").ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<RenameOrganizationHandler>().Handle(platform, "org-nope", new RenameOrganizationCommand("X"), null).ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<SetOrganizationStatusHandler>().Handle(platform, "org-nope", new SetOrganizationStatusCommand(true), null).ErrorCode);
    }

    [Fact]
    public void The_platform_lists_every_organization_with_its_products_and_administrators()
    {
        using var host = new PlatformTestHost();

        var organizations = host.Handler<GetOrganizationsHandler>().Handle(PlatformTestHost.PlatformAdministrator).Value!;

        Assert.Equal(["org-a", "org-b", "org-c"], organizations.Select(organization => organization.OrganizationId));
        var orgA = organizations.Single(organization => organization.OrganizationId == "org-a");
        Assert.Contains(TestProducts.Scoped, orgA.EnabledProductIds);
        Assert.Contains(PlatformTestHost.AccessManagerA, orgA.AdministratorUserIds);
        Assert.Equal("Disabled", organizations.Single(organization => organization.OrganizationId == "org-c").Status);
    }

    [Fact]
    public void An_administrator_sees_only_the_organizations_they_administer()
    {
        using var host = new PlatformTestHost();

        Assert.Equal(["org-a"], host.Handler<GetAdministrableOrganizationsHandler>().Handle(PlatformTestHost.AccessManagerA).Value!.Select(organization => organization.OrganizationId));
        Assert.Equal(["org-b"], host.Handler<GetAdministrableOrganizationsHandler>().Handle(PlatformTestHost.AccessManagerB).Value!.Select(organization => organization.OrganizationId));
        Assert.Empty(host.Handler<GetAdministrableOrganizationsHandler>().Handle(PlatformTestHost.NonAdministrator).Value!);
        Assert.Equal(OperationErrorCodes.Unauthenticated, host.Handler<GetAdministrableOrganizationsHandler>().Handle("").ErrorCode);
    }
}
