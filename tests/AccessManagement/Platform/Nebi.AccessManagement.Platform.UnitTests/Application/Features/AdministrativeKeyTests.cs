using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationAdministrators.AssignOrganizationAdministrator;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationAdministrators.RevokeOrganizationAdministrator;
using Nebi.AccessManagement.Platform.UnitTests.Fixtures;
using Nebi.Authorization.Common.Errors;

namespace Nebi.AccessManagement.Platform.UnitTests.Application.Features;

/// <summary>
/// The seven administrative permission keys, one by one, through the real engine: held by an
/// appointed Organization Administrator, missing for an ordinary member and for another
/// organization's administrator, and granted and revoked all together by the appointment — there
/// is no narrower appointment.
/// </summary>
public class AdministrativeKeyTests
{
    private const string Access = AdministrativePermissions.AccessProductId;

    public static TheoryData<string> Keys => new([.. AdministrativePermissions.All]);

    [Fact]
    public void The_administrative_product_declares_exactly_seven_keys()
    {
        Assert.Equal(
            ["access.assignment.manage", "access.audit.read", "access.directory.read", "access.group.manage", "access.permission.manage", "access.role.manage", "access.scope.manage"],
            AdministrativePermissions.All.OrderBy(key => key, StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Keys))]
    public void The_organization_administrator_holds_the_key_through_the_appointment_assignment(string key)
    {
        using var host = new PlatformTestHost();

        var result = host.Decide(PlatformTestHost.AccessManagerA, Access, key);

        Assert.True(result.Allowed, $"{key}: {result.Reason}");
        Assert.Equal(["assignment-a-access-manager"], result.Via);
    }

    [Theory]
    [MemberData(nameof(Keys))]
    public void An_ordinary_member_does_not_hold_the_key(string key)
    {
        using var host = new PlatformTestHost();

        var result = host.Decide(PlatformTestHost.NonAdministrator, Access, key);

        Assert.False(result.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, result.Reason);
        Assert.Empty(result.Via);
    }

    [Theory]
    [MemberData(nameof(Keys))]
    public void Another_organizations_administrator_does_not_hold_the_key_here(string key)
    {
        using var host = new PlatformTestHost();

        Assert.Equal(DecisionReasonCodes.OrganizationNotAMember, host.Decide(PlatformTestHost.AccessManagerB, Access, key).Reason);
        Assert.True(host.Decide(PlatformTestHost.AccessManagerB, Access, key, "org-b").Allowed);
    }

    [Fact]
    public void The_appointment_grants_all_seven_keys_at_once_and_the_revocation_removes_all_seven()
    {
        using var host = new PlatformTestHost();
        const string appointee = "user-tamar";

        foreach (var key in AdministrativePermissions.All)
        {
            Assert.Equal(DecisionReasonCodes.NoGrant, host.Decide(appointee, Access, key).Reason);
        }

        var appointed = host.Handler<AssignOrganizationAdministratorHandler>().Handle(PlatformTestHost.PlatformAdministrator, "org-a", appointee, null);
        Assert.True(appointed.Succeeded, appointed.Message);

        foreach (var key in AdministrativePermissions.All)
        {
            Assert.True(host.Decide(appointee, Access, key).Allowed, key);
        }

        var revoked = host.Handler<RevokeOrganizationAdministratorHandler>().Handle(PlatformTestHost.PlatformAdministrator, "org-a", appointee, null);
        Assert.True(revoked.Succeeded, revoked.Message);

        foreach (var key in AdministrativePermissions.All)
        {
            Assert.Equal(DecisionReasonCodes.NoGrant, host.Decide(appointee, Access, key).Reason);
        }
    }

    [Fact]
    public void The_platform_administrator_is_not_a_member_and_the_engine_says_so_while_the_platform_api_acts_on_the_trusted_row()
    {
        using var host = new PlatformTestHost();

        Assert.Equal(DecisionReasonCodes.OrganizationNotAMember, host.Decide(PlatformTestHost.PlatformAdministrator, Access, AdministrativePermissions.RoleManage).Reason);
        Assert.Contains(host.Reader.GetCurrent().Tables.PlatformAdministrators, row => row.UserId == PlatformTestHost.PlatformAdministrator && row.Status == EntityStatus.Active);
    }
}
