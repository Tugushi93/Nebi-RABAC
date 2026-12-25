using EntityStatus = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.HR.Core.Application.Features.Assignments.CreateAssignment;
using Nebi.AccessManagement.HR.Core.Application.Features.GroupMembers.AddGroupMember;
using Nebi.AccessManagement.HR.Core.Application.Features.Groups.CreateGroup;
using Nebi.AccessManagement.HR.Core.Application.Features.Permissions.AddRolePermission;
using Nebi.AccessManagement.HR.Core.Application.Features.Permissions.GetPermissions;
using Nebi.AccessManagement.HR.Core.Application.Features.Permissions.RemoveRolePermission;
using Nebi.AccessManagement.HR.Core.Application.Features.Roles.CreateRole;
using Nebi.AccessManagement.HR.Core.Application.Features.Users.GetUserAccess;
using Nebi.AccessManagement.HR.UnitTests.Fixtures;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;

namespace Nebi.AccessManagement.HR.UnitTests.Application.Features.Permissions;

/// <summary>The HR permission catalogue, and what attaching a key to a role does.</summary>
public class PermissionTests
{
    [Fact]
    public void The_catalogue_lists_only_this_product_keys_with_their_dimension_and_status()
    {
        using var host = new HrTestHost();

        var catalogue = host.Handler<GetPermissionsHandler>().Handle(HrTestHost.Context()).Value!;

        Assert.NotEmpty(catalogue);
        Assert.All(catalogue, permission => Assert.Equal("hr", permission.ProductId));
        Assert.All(catalogue, permission => Assert.StartsWith("hr.", permission.PermissionKey));
        Assert.DoesNotContain(catalogue, permission => permission.PermissionKey == "crm.customer.read");
        Assert.Contains(catalogue, permission => permission.PermissionKey == "hr.employee.list" && permission.Status == "Active");
        Assert.Equal(catalogue.OrderBy(permission => permission.PermissionKey, StringComparer.Ordinal), catalogue);
    }

    [Fact]
    public void A_retired_key_stays_in_the_catalogue_as_Disabled()
    {
        using var host = new HrTestHost();

        var retired = Assert.Single(host.Handler<GetPermissionsHandler>().Handle(HrTestHost.Context()).Value!, permission => permission.PermissionKey == "hr.employee.delete");

        Assert.Equal("Disabled", retired.Status);
    }

    [Fact]
    public void Attaching_and_removing_a_key_changes_the_next_decision()
    {
        // Bidzina is an active member of org-a who holds nothing in HR.
        using var host = new HrTestHost();
        var context = HrTestHost.Context();

        Assert.True(host.Handler<CreateRoleHandler>().Handle(context, new CreateRoleCommand("Bare", "role-bare")).Succeeded);
        Assert.True(host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Bare", "grp-bare")).Succeeded);
        Assert.True(host.Handler<CreateAssignmentHandler>().Handle(context, "grp-bare", new CreateAssignmentCommand("role-bare", "assignment-bare")).Succeeded);
        host.Reach("assignment-bare");
        Assert.True(host.Handler<AddGroupMemberHandler>().Handle(context, "grp-bare", "user-bidzina").Succeeded);

        // A role with no keys grants nothing, however many groups hold it.
        Assert.Equal(DecisionReasonCodes.NoGrant, host.Holds("user-bidzina", "hr.employee.list").Reason);

        Assert.True(host.Handler<AddRolePermissionHandler>().Handle(context, "role-bare", "hr.employee.list").Succeeded);
        var granted = host.Holds("user-bidzina", "hr.employee.list");
        Assert.True(granted.Allowed);
        Assert.Equal(["assignment-bare"], granted.Via);

        Assert.True(host.Handler<RemoveRolePermissionHandler>().Handle(context, "role-bare", "hr.employee.list").Succeeded);
        Assert.False(host.Holds("user-bidzina", "hr.employee.list").Allowed);
    }

    [Fact]
    public void Attaching_a_key_twice_is_a_conflict()
    {
        using var host = new HrTestHost();

        var result = host.Handler<AddRolePermissionHandler>().Handle(HrTestHost.Context(), "role-a-hr-manager", "hr.employee.list");

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Conflict, result.ErrorCode);
    }

    [Fact]
    public void An_unknown_key_cannot_be_attached_and_cannot_be_removed()
    {
        using var host = new HrTestHost();
        var context = HrTestHost.Context();

        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<AddRolePermissionHandler>().Handle(context, "role-a-hr-manager", "hr.nope").ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<RemoveRolePermissionHandler>().Handle(context, "role-a-hr-manager", "hr.nope").ErrorCode);
    }

    [Fact]
    public void A_key_of_another_product_cannot_be_attached_to_a_role_of_this_one()
    {
        using var host = new HrTestHost();
        var before = host.Reader.GetCurrent().Revision;

        var result = host.Handler<AddRolePermissionHandler>().Handle(HrTestHost.Context(), "role-a-hr-manager", "crm.customer.read");

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.ValidationFailed, result.ErrorCode);
        Assert.Contains("belongs to product", result.Message);
        Assert.Equal(before, host.Reader.GetCurrent().Revision);
    }

    [Fact]
    public void A_key_removed_from_one_role_is_kept_while_another_assignment_still_carries_it()
    {
        using var host = new HrTestHost();
        var context = HrTestHost.Context();

        // A second role carrying the same key, on a second group the member is also in.
        Assert.True(host.Handler<CreateRoleHandler>().Handle(context, new CreateRoleCommand("Backup", "role-backup", ["hr.employee.list"])).Succeeded);
        Assert.True(host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Backup", "grp-backup")).Succeeded);
        Assert.True(host.Handler<CreateAssignmentHandler>().Handle(context, "grp-backup", new CreateAssignmentCommand("role-backup", "assignment-backup")).Succeeded);
        host.Reach("assignment-backup");
        Assert.True(host.Handler<AddGroupMemberHandler>().Handle(context, "grp-backup", "user-nino").Succeeded);

        var both = host.Holds("user-nino", "hr.employee.list");
        Assert.True(both.Allowed);
        Assert.Equal(["assignment-a-hr-manager", "assignment-backup"], both.Via.OrderBy(id => id, StringComparer.Ordinal));

        // Revoked from the seeded role: still held through the backup.
        Assert.True(host.Handler<RemoveRolePermissionHandler>().Handle(context, "role-a-hr-manager", "hr.employee.list").Succeeded);
        var one = host.Holds("user-nino", "hr.employee.list");
        Assert.True(one.Allowed);
        Assert.Equal(["assignment-backup"], one.Via);

        // Revoked from the final one: gone.
        Assert.True(host.Handler<RemoveRolePermissionHandler>().Handle(context, "role-backup", "hr.employee.list").Succeeded);
        Assert.False(host.Holds("user-nino", "hr.employee.list").Allowed);
    }

    // ---- configured versus effective -----------------------------------------------------------

    [Fact]
    public void Configured_and_effective_agree_for_a_member_in_good_standing()
    {
        using var host = new HrTestHost();

        var access = host.Handler<GetUserAccessHandler>().Handle(HrTestHost.Context(), "user-nino").Value!;

        Assert.Equal("allowed", access.Reason);
        Assert.Contains("hr.employee.list", access.ConfiguredPermissions);
        Assert.Contains("hr.employee.list", access.EffectivePermissions);
        Assert.Contains(access.Assignments, assignment => assignment.AssignmentId == "assignment-a-hr-manager");
        Assert.Empty(access.EffectivePermissions.Except(access.ConfiguredPermissions, StringComparer.OrdinalIgnoreCase));
        Assert.Equal(
            access.ConfiguredPermissions.Except(access.EffectivePermissions, StringComparer.OrdinalIgnoreCase).OrderBy(key => key, StringComparer.Ordinal),
            access.IneffectivePermissions.Select(permission => permission.PermissionKey).OrderBy(key => key, StringComparer.Ordinal));
    }

    [Fact]
    public void A_disabled_user_keeps_the_configuration_and_loses_all_of_its_effect()
    {
        // Ana is disabled and is seeded with configuration of her own only in HR; here she is
        // given a membership first, through the store, so the two concepts can be told apart.
        using var host = new HrTestHost(TestSeed.With(tables => tables with
        {
            GroupMemberships = [.. tables.GroupMemberships, new GroupMembership("mem-ana-a", "grp-a-hr-managers")]
        }));

        var access = host.Handler<GetUserAccessHandler>().Handle(HrTestHost.Context(), "user-ana").Value!;

        Assert.Equal("Disabled", access.UserStatus);
        Assert.Equal(DecisionReasonCodes.UserDisabled, access.Reason);
        Assert.Contains("hr.employee.list", access.ConfiguredPermissions);
        Assert.Empty(access.EffectivePermissions);
        Assert.All(access.IneffectivePermissions, permission => Assert.Equal(DecisionReasonCodes.UserDisabled, permission.Reason));
        Assert.Equal(DecisionReasonCodes.UserDisabled, host.Holds("user-ana", "hr.employee.list").Reason);
    }

    [Fact]
    public void A_disabled_membership_keeps_the_configuration_and_loses_all_of_its_effect()
    {
        using var host = new HrTestHost(TestSeed.With(tables => tables with
        {
            OrganizationMemberships =
            [
                .. tables.OrganizationMemberships.Select(membership => membership.MembershipId == "mem-nino-a"
                    ? membership with { Status = EntityStatus.Disabled }
                    : membership)
            ]
        }));

        var access = host.Handler<GetUserAccessHandler>().Handle(HrTestHost.Context(), "user-nino").Value!;

        Assert.Equal("Disabled", access.MembershipStatus);
        Assert.Equal(DecisionReasonCodes.OrganizationNotAMember, access.Reason);
        Assert.Contains("hr.employee.list", access.ConfiguredPermissions);
        Assert.Empty(access.EffectivePermissions);
    }

    [Fact]
    public void A_globally_disabled_product_keeps_the_configuration_and_loses_all_of_its_effect()
    {
        // Read as the platform tier: an organization administrator cannot administer a product
        // that is globally off, and that guard is not weakened to make this readable.
        using var host = new HrTestHost(TestSeed.WithHrDisabledGlobally());

        var access = host.Handler<GetUserAccessHandler>()
            .Handle(HrTestHost.Context("org-a", HrTestHost.PlatformAdministrator), "user-nino").Value!;

        Assert.Equal("Disabled", access.ProductStatus);
        Assert.Equal(DecisionReasonCodes.ProductInactive, access.Reason);
        Assert.Contains("hr.employee.list", access.ConfiguredPermissions);
        Assert.Empty(access.EffectivePermissions);
        Assert.Equal(DecisionReasonCodes.ProductInactive, host.Holds("user-nino", "hr.employee.list").Reason);
    }

    [Fact]
    public void A_product_not_enabled_for_the_organization_keeps_the_configuration_and_loses_all_of_its_effect()
    {
        using var host = new HrTestHost(TestSeed.WithoutProductIn("org-a"));

        var access = host.Handler<GetUserAccessHandler>()
            .Handle(HrTestHost.Context("org-a", HrTestHost.PlatformAdministrator), "user-nino").Value!;

        Assert.False(access.IsProductEnabled);
        Assert.Equal(DecisionReasonCodes.ProductNotEnabledForOrganization, access.Reason);
        Assert.Contains("hr.employee.list", access.ConfiguredPermissions);
        Assert.Empty(access.EffectivePermissions);
    }

    [Fact]
    public void A_retired_key_is_configured_and_not_effective()
    {
        // A role may still carry a key the catalogue no longer offers. The engine refuses it as
        // unknown; the summary must say the same rather than listing it as usable.
        using var host = new HrTestHost(TestSeed.WithPermissionRetired("hr.employee.list"));

        var access = host.Handler<GetUserAccessHandler>().Handle(HrTestHost.Context(), "user-nino").Value!;

        Assert.Equal("allowed", access.Reason);
        Assert.Contains("hr.employee.list", access.ConfiguredPermissions);
        Assert.DoesNotContain("hr.employee.list", access.EffectivePermissions);
        Assert.Contains(access.IneffectivePermissions, permission =>
            permission.PermissionKey == "hr.employee.list" && permission.Reason == DecisionReasonCodes.UnknownPermission);
        Assert.Equal(DecisionReasonCodes.UnknownPermission, host.Holds("user-nino", "hr.employee.list").Reason);
    }

    [Fact]
    public void Both_lists_are_distinct_and_ordered()
    {
        using var host = new HrTestHost();

        var access = host.Handler<GetUserAccessHandler>().Handle(HrTestHost.Context(), "user-nino").Value!;

        Assert.Equal(access.ConfiguredPermissions.Distinct(StringComparer.OrdinalIgnoreCase).Count(), access.ConfiguredPermissions.Count);
        Assert.Equal(access.ConfiguredPermissions.OrderBy(key => key, StringComparer.Ordinal), access.ConfiguredPermissions);
        Assert.Equal(access.EffectivePermissions.OrderBy(key => key, StringComparer.Ordinal), access.EffectivePermissions);
    }
}
