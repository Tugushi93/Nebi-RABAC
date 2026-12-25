using EntityStatus = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationAdministrators.AssignOrganizationAdministrator;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationAdministrators.GetOrganizationAdministrators;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationAdministrators.RevokeOrganizationAdministrator;
using Nebi.AccessManagement.Platform.Core.Application.Features.Organizations.GetAdministrableOrganizations;
using Nebi.AccessManagement.Platform.UnitTests.Fixtures;

namespace Nebi.AccessManagement.Platform.UnitTests.Application.Features.OrganizationAdministrators;

/// <summary>
/// Who administers an organization, and what appointing them actually grants.
/// </summary>
/// <remarks>
/// Appointment is not an ordinary group operation: it is the one way into the access product,
/// which organization administrators are refused. What it grants is checked through the real
/// engine, as administrative rights are held through the same chain as any other permission.
/// </remarks>
public class OrganizationAdministratorTests
{
    private const string Platform = PlatformTestHost.PlatformAdministrator;

    [Fact]
    public void Appointing_an_administrator_gives_them_every_administrative_key_in_that_organization_only()
    {
        using var host = new PlatformTestHost();

        Assert.Empty(host.Handler<GetAdministrableOrganizationsHandler>().Handle("user-bidzina").Value!);

        Assert.True(host.Handler<AssignOrganizationAdministratorHandler>().Handle(Platform, "org-a", "user-bidzina", null).Succeeded);

        Assert.True(host.Decide("user-bidzina", "access", "access.group.manage").Allowed);
        Assert.True(host.Decide("user-bidzina", "access", "access.audit.read").Allowed);
        Assert.False(host.Decide("user-bidzina", "access", "access.group.manage", organizationId: "org-b").Allowed);
        Assert.Equal(["org-a"], host.Handler<GetAdministrableOrganizationsHandler>().Handle("user-bidzina").Value!.Select(organization => organization.OrganizationId));

        var listed = Assert.Single(host.Handler<GetOrganizationAdministratorsHandler>().Handle(Platform, "org-a").Value!, administrator => administrator.UserId == "user-bidzina");
        Assert.True(listed.ActiveOrganizationMember);
        Assert.Equal("Active", listed.Status);

        // No product permission comes with it.
        Assert.False(host.Decide("user-bidzina", TestProducts.Standard, TestProducts.StandardPermission).Allowed);
    }

    [Fact]
    public void Revoking_removes_the_keys_and_keeps_the_membership_and_the_other_administrators()
    {
        using var host = new PlatformTestHost();

        Assert.True(host.Handler<AssignOrganizationAdministratorHandler>().Handle(Platform, "org-a", "user-bidzina", null).Succeeded);
        Assert.True(host.Handler<RevokeOrganizationAdministratorHandler>().Handle(Platform, "org-a", "user-bidzina", null).Succeeded);

        Assert.False(host.Decide("user-bidzina", "access", "access.group.manage").Allowed);
        Assert.True(host.Decide(PlatformTestHost.AccessManagerA, "access", "access.group.manage").Allowed);
        Assert.True(host.Reader.GetCurrent().IsActiveMember("user-bidzina", "org-a"));
        Assert.DoesNotContain(host.Handler<GetOrganizationAdministratorsHandler>().Handle(Platform, "org-a").Value!, administrator => administrator.UserId == "user-bidzina");
    }

    [Fact]
    public void Appointing_twice_is_a_conflict_and_revoking_a_non_administrator_is_not_found()
    {
        using var host = new PlatformTestHost();

        Assert.True(host.Handler<AssignOrganizationAdministratorHandler>().Handle(Platform, "org-a", "user-bidzina", null).Succeeded);
        var again = host.Handler<AssignOrganizationAdministratorHandler>().Handle(Platform, "org-a", "user-bidzina", null);

        Assert.Equal(OperationErrorCodes.Conflict, again.ErrorCode);
        Assert.Single(host.Reader.GetCurrent().AuditRecords, record => record.Action == "organization.administrator.assigned" && record.NewValue == "user-bidzina");

        // Giorgi belongs to org-a and administers nothing.
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<RevokeOrganizationAdministratorHandler>().Handle(Platform, "org-a", "user-giorgi", null).ErrorCode);
    }

    [Fact]
    public void A_non_member_a_disabled_user_or_an_unknown_user_cannot_be_appointed()
    {
        // Membership is owned by the identity system; this API reads it and never writes it.
        using var host = new PlatformTestHost();

        var nonMember = host.Handler<AssignOrganizationAdministratorHandler>().Handle(Platform, "org-a", "user-mariam", null);
        var disabled = host.Handler<AssignOrganizationAdministratorHandler>().Handle(Platform, "org-a", "user-ana", null);
        var unknown = host.Handler<AssignOrganizationAdministratorHandler>().Handle(Platform, "org-a", "user-nobody", null);

        Assert.Equal(OperationErrorCodes.ValidationFailed, nonMember.ErrorCode);
        Assert.Contains("identity system", nonMember.Message);
        Assert.Equal(OperationErrorCodes.ValidationFailed, disabled.ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, unknown.ErrorCode);
    }

    [Fact]
    public void An_organization_administrator_cannot_appoint_or_revoke_one()
    {
        // Otherwise an administrator could appoint themselves whatever they were missing.
        using var host = new PlatformTestHost();

        Assert.Equal(OperationErrorCodes.Forbidden, host.Handler<AssignOrganizationAdministratorHandler>().Handle(PlatformTestHost.AccessManagerA, "org-a", "user-bidzina", null).ErrorCode);
        Assert.Equal(OperationErrorCodes.Forbidden, host.Handler<RevokeOrganizationAdministratorHandler>().Handle(PlatformTestHost.AccessManagerB, "org-a", PlatformTestHost.AccessManagerA, null).ErrorCode);
        Assert.Equal(OperationErrorCodes.Forbidden, host.Handler<GetOrganizationAdministratorsHandler>().Handle(PlatformTestHost.AccessManagerA, "org-a").ErrorCode);

        Assert.False(host.Decide("user-bidzina", "access", "access.group.manage").Allowed);
        Assert.True(host.Decide(PlatformTestHost.AccessManagerA, "access", "access.group.manage").Allowed);
    }

    [Fact]
    public void A_disabled_administrator_keeps_the_appointment_and_loses_its_effect()
    {
        using var host = new PlatformTestHost(TestSeed.With(tables => tables with
        {
            Users = [.. tables.Users.Select(user => user.UserId == PlatformTestHost.AccessManagerA ? user with { Status = EntityStatus.Disabled } : user)]
        }));

        var listed = Assert.Single(host.Handler<GetOrganizationAdministratorsHandler>().Handle(Platform, "org-a").Value!, administrator => administrator.UserId == PlatformTestHost.AccessManagerA);

        Assert.Equal("Disabled", listed.Status);
        Assert.False(host.Decide(PlatformTestHost.AccessManagerA, "access", "access.group.manage").Allowed);
        Assert.Empty(host.Handler<GetAdministrableOrganizationsHandler>().Handle(PlatformTestHost.AccessManagerA).Value!);
    }

    [Fact]
    public void An_administrator_of_one_organization_holds_nothing_in_another()
    {
        using var host = new PlatformTestHost();

        Assert.True(host.Decide(PlatformTestHost.AccessManagerA, "access", "access.group.manage", organizationId: "org-a").Allowed);
        Assert.False(host.Decide(PlatformTestHost.AccessManagerA, "access", "access.group.manage", organizationId: "org-b").Allowed);
        Assert.False(host.Decide(PlatformTestHost.AccessManagerB, "access", "access.group.manage", organizationId: "org-a").Allowed);
    }

    [Fact]
    public void A_platform_administrator_holds_no_product_permission_anywhere()
    {
        // Platform authority is administrative. The engine never reads it.
        using var host = new PlatformTestHost();

        Assert.False(host.Decide(Platform, TestProducts.Standard, TestProducts.StandardPermission).Allowed);
        Assert.False(host.Decide(Platform, "access", "access.group.manage").Allowed);
    }
}
