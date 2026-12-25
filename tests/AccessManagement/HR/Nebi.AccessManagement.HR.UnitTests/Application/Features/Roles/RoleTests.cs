using EntityStatus = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.HR.Core.Application.Features.Assignments.CreateAssignment;
using Nebi.AccessManagement.HR.Core.Application.Features.Assignments.RemoveAssignment;
using Nebi.AccessManagement.HR.Core.Application.Features.Permissions.AddRolePermission;
using Nebi.AccessManagement.HR.Core.Application.Features.Permissions.RemoveRolePermission;
using Nebi.AccessManagement.HR.Core.Application.Features.Roles.CreateRole;
using Nebi.AccessManagement.HR.Core.Application.Features.Roles.DeleteRole;
using Nebi.AccessManagement.HR.Core.Application.Features.Roles.GetRole;
using Nebi.AccessManagement.HR.Core.Application.Features.Roles.GetRoles;
using Nebi.AccessManagement.HR.Core.Application.Features.Roles.UpdateRole;
using Nebi.AccessManagement.HR.UnitTests.Fixtures;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;

namespace Nebi.AccessManagement.HR.UnitTests.Application.Features.Roles;

/// <summary>HR roles: a flat list of permission keys, owned by one organization.</summary>
public class RoleTests
{
    [Fact]
    public void A_custom_role_is_created_without_permissions()
    {
        using var host = new HrTestHost();

        var result = host.Handler<CreateRoleHandler>().Handle(HrTestHost.Context(), new CreateRoleCommand("Empty", "role-empty"));

        Assert.True(result.Succeeded);
        Assert.Equal("Custom", result.Value!.RoleType);
        Assert.Null(result.Value.TemplateRoleId);
        Assert.Empty(result.Value.PermissionKeys);
        Assert.Equal("org-a", result.Value.OrganizationId);
        Assert.Equal("hr", result.Value.ProductId);
    }

    [Fact]
    public void A_custom_role_is_created_with_permissions_from_this_product_catalogue()
    {
        using var host = new HrTestHost();

        var result = host.Handler<CreateRoleHandler>()
            .Handle(HrTestHost.Context(), new CreateRoleCommand("Full", "role-full", ["hr.employee.list", "hr.profile.read", "hr.employee.list"]));

        Assert.True(result.Succeeded);
        Assert.Equal(["hr.employee.list", "hr.profile.read"], result.Value!.PermissionKeys);
        Assert.Equal(["hr.employee.list", "hr.profile.read"], host.Reader.GetCurrent().GetRolePermissions("role-full"));
    }

    [Fact]
    public void A_role_needs_a_name()
    {
        using var host = new HrTestHost();

        var result = host.Handler<CreateRoleHandler>().Handle(HrTestHost.Context(), new CreateRoleCommand(" ", "role-nameless"));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.ValidationFailed, result.ErrorCode);
        Assert.Null(host.Reader.GetCurrent().FindRole("role-nameless"));
    }

    [Fact]
    public void A_duplicate_role_identifier_or_name_is_refused()
    {
        using var host = new HrTestHost();
        var context = HrTestHost.Context();
        var name = host.Reader.GetCurrent().FindRole("role-a-hr-manager")!.Name;

        var sameId = host.Handler<CreateRoleHandler>().Handle(context, new CreateRoleCommand("Fresh", "role-a-hr-manager"));
        var sameName = host.Handler<CreateRoleHandler>().Handle(context, new CreateRoleCommand(name.ToUpperInvariant(), "role-fresh"));

        Assert.Equal(OperationErrorCodes.Conflict, sameId.ErrorCode);
        Assert.Equal(OperationErrorCodes.Conflict, sameName.ErrorCode);
        Assert.Null(host.Reader.GetCurrent().FindRole("role-fresh"));
    }

    [Fact]
    public void A_role_cannot_be_created_with_an_unknown_or_retired_or_foreign_permission()
    {
        using var host = new HrTestHost();
        var context = HrTestHost.Context();

        var unknown = host.Handler<CreateRoleHandler>().Handle(context, new CreateRoleCommand("U", "role-u", ["hr.does.not.exist"]));
        var retired = host.Handler<CreateRoleHandler>().Handle(context, new CreateRoleCommand("R", "role-r", ["hr.employee.delete"]));
        var foreign = host.Handler<CreateRoleHandler>().Handle(context, new CreateRoleCommand("F", "role-f", ["crm.customer.read"]));

        Assert.Equal(OperationErrorCodes.ValidationFailed, unknown.ErrorCode);
        Assert.Equal(OperationErrorCodes.ValidationFailed, retired.ErrorCode);
        Assert.Equal(OperationErrorCodes.ValidationFailed, foreign.ErrorCode);
        Assert.Contains("belongs to product", foreign.Message);

        var view = host.Reader.GetCurrent();
        Assert.Null(view.FindRole("role-u"));
        Assert.Null(view.FindRole("role-r"));
        Assert.Null(view.FindRole("role-f"));
    }

    [Fact]
    public void A_role_is_renamed_without_changing_what_it_carries()
    {
        using var host = new HrTestHost();

        var result = host.Handler<UpdateRoleHandler>().Handle(HrTestHost.Context(), "role-a-hr-manager", new UpdateRoleCommand("Renamed"));

        Assert.True(result.Succeeded);
        Assert.Equal("Renamed", result.Value!.Name);
        Assert.Contains("hr.employee.list", result.Value.PermissionKeys);
        Assert.True(host.Holds("user-nino", "hr.employee.list").Allowed);
    }

    [Fact]
    public void An_unknown_role_is_not_found_for_read_rename_and_delete()
    {
        using var host = new HrTestHost();
        var context = HrTestHost.Context();

        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<GetRoleHandler>().Handle(context, "role-nope").ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<UpdateRoleHandler>().Handle(context, "role-nope", new UpdateRoleCommand("x")).ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<DeleteRoleHandler>().Handle(context, "role-nope").ErrorCode);
    }

    [Fact]
    public void A_role_of_another_product_is_not_visible_from_here()
    {
        using var host = new HrTestHost();
        var context = HrTestHost.Context();

        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<GetRoleHandler>().Handle(context, "role-a-crm-operator").ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<UpdateRoleHandler>().Handle(context, "role-a-crm-operator", new UpdateRoleCommand("Stolen")).ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<DeleteRoleHandler>().Handle(context, "role-a-crm-operator").ErrorCode);
        Assert.DoesNotContain(host.Handler<GetRolesHandler>().Handle(context).Value!, role => role.RoleId == "role-a-crm-operator");
        Assert.NotNull(host.Reader.GetCurrent().FindRole("role-a-crm-operator"));
    }

    [Fact]
    public void Roles_are_listed_for_this_product_and_organization_only()
    {
        using var host = new HrTestHost();

        var roles = host.Handler<GetRolesHandler>().Handle(HrTestHost.Context()).Value!;

        Assert.All(roles, role => Assert.Equal("hr", role.ProductId));
        Assert.All(roles, role => Assert.Equal("org-a", role.OrganizationId));
        var seeded = Assert.Single(roles, role => role.RoleId == "role-a-hr-manager");
        Assert.Equal("Default", seeded.RoleType);
        Assert.Equal("tmpl-hr-manager", seeded.TemplateRoleId);
    }

    [Fact]
    public void A_Default_role_cannot_be_deleted_but_its_permissions_can_be_customised()
    {
        // Re-enabling the product would put a Default role back, and any group still expecting it
        // would have been broken in the meantime. Its permissions are the organization's to shape.
        using var host = new HrTestHost();
        var context = HrTestHost.Context();

        var delete = host.Handler<DeleteRoleHandler>().Handle(context, "role-a-hr-manager");
        Assert.False(delete.Succeeded);
        Assert.Equal(OperationErrorCodes.Conflict, delete.ErrorCode);

        Assert.True(host.Handler<RemoveRolePermissionHandler>().Handle(context, "role-a-hr-manager", "hr.employee.list").Succeeded);
        Assert.False(host.Holds("user-nino", "hr.employee.list").Allowed);
    }

    [Fact]
    public void A_role_a_group_still_holds_cannot_be_deleted_and_can_once_it_is_unassigned()
    {
        using var host = new HrTestHost();
        var context = HrTestHost.Context();

        Assert.True(host.Handler<CreateRoleHandler>().Handle(context, new CreateRoleCommand("Temp", "role-temp", ["hr.employee.list"])).Succeeded);
        Assert.True(host.Handler<CreateAssignmentHandler>().Handle(context, "grp-a-hr-managers", new CreateAssignmentCommand("role-temp")).Succeeded);

        var held = host.Handler<DeleteRoleHandler>().Handle(context, "role-temp");
        Assert.False(held.Succeeded);
        Assert.Equal(OperationErrorCodes.Conflict, held.ErrorCode);
        Assert.Contains("grp-a-hr-managers", held.Message);

        Assert.True(host.Handler<RemoveAssignmentHandler>().Handle(context, "grp-a-hr-managers", "role-temp").Succeeded);
        Assert.True(host.Handler<DeleteRoleHandler>().Handle(context, "role-temp").Succeeded);
        Assert.Null(host.Reader.GetCurrent().FindRole("role-temp"));
        Assert.Empty(host.Reader.GetCurrent().GetRolePermissions("role-temp"));
    }

    [Fact]
    public void Changing_a_role_changes_what_every_holder_can_do_next()
    {
        using var host = new HrTestHost();
        var context = HrTestHost.Context();

        Assert.True(host.Handler<RemoveRolePermissionHandler>().Handle(context, "role-a-hr-manager", "hr.employee.list").Succeeded);
        Assert.False(host.Holds("user-nino", "hr.employee.list").Allowed);

        Assert.True(host.Handler<AddRolePermissionHandler>().Handle(context, "role-a-hr-manager", "hr.employee.list").Succeeded);
        Assert.True(host.Holds("user-nino", "hr.employee.list").Allowed);
    }

    // ---- organization-specific ownership --------------------------------------------------------

    [Fact]
    public void Roles_of_the_same_name_in_two_organizations_are_independent()
    {
        // The mandatory regression: editing one organization's role changes nothing for another.
        using var host = new HrTestHost();
        var orgA = HrTestHost.Context("org-a", HrTestHost.AccessManagerA);
        var orgB = HrTestHost.Context("org-b", HrTestHost.AccessManagerB);

        Assert.True(host.Handler<CreateRoleHandler>().Handle(orgA, new CreateRoleCommand("Desk", "role-a-desk", ["hr.employee.list", "hr.profile.read"])).Succeeded);
        Assert.True(host.Handler<CreateRoleHandler>().Handle(orgB, new CreateRoleCommand("Desk", "role-b-desk", ["hr.employee.list", "hr.profile.read"])).Succeeded);

        Assert.True(host.Handler<RemoveRolePermissionHandler>().Handle(orgA, "role-a-desk", "hr.profile.read").Succeeded);
        Assert.True(host.Handler<UpdateRoleHandler>().Handle(orgA, "role-a-desk", new UpdateRoleCommand("Desk A")).Succeeded);

        var b = host.Handler<GetRoleHandler>().Handle(orgB, "role-b-desk").Value!;
        Assert.Equal("Desk", b.Name);
        Assert.Equal(["hr.employee.list", "hr.profile.read"], b.PermissionKeys);

        // Organization A cannot reach organization B's role at all.
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<GetRoleHandler>().Handle(orgA, "role-b-desk").ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<RemoveRolePermissionHandler>().Handle(orgA, "role-b-desk", "hr.employee.list").ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<DeleteRoleHandler>().Handle(orgA, "role-b-desk").ErrorCode);
        Assert.DoesNotContain(host.Handler<GetRolesHandler>().Handle(orgA).Value!, role => role.RoleId == "role-b-desk");
    }
}
