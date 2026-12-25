using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.HR.Core.Application.Features.Assignments.RemoveAssignment;
using Nebi.AccessManagement.HR.Core.Application.Features.Groups.DeleteGroup;
using Nebi.AccessManagement.HR.Core.Application.Features.Scopes.ConfigureAssignmentScope;
using Nebi.AccessManagement.HR.Core.Application.Features.Scopes.GetAssignmentScope;
using Nebi.AccessManagement.HR.Core.Application.Features.Scopes.RemoveAssignmentScope;
using Nebi.AccessManagement.HR.Core.Application.Features.Users.GetUserAccess;
using Nebi.AccessManagement.HR.UnitTests.Fixtures;
using Nebi.Authorization.Common.Errors;

namespace Nebi.AccessManagement.HR.UnitTests.Application.Features.Scopes;

/// <summary>
/// The reach of an HR assignment: how it is configured, and what the engine does with it next.
/// </summary>
/// <remarks>
/// Scope belongs to the assignment. Every test here configures a reach through HR's own use case
/// and then asks the real engine about a named target, so the assertion is about what the
/// configuration change did, not about what was stored.
/// </remarks>
public class ScopeConfigurationTests
{
    private const string Manager = "assignment-a-hr-manager";

    [Fact]
    public void Changing_the_scope_of_an_assignment_changes_the_next_decision()
    {
        using var host = new HrTestHost();

        // Nino reaches Finance. emp-a-it-1 is in IT.
        Assert.True(host.Decide("user-nino", "hr.employee.update", target: "emp-a-finance-1").Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, host.Decide("user-nino", "hr.employee.update", target: "emp-a-it-1").Reason);

        var result = host.Handler<ConfigureAssignmentScopeHandler>().Handle(
            HrTestHost.Context(),
            Manager,
            new ConfigureAssignmentScopeCommand([new ScopeRowRequest("DirectoryGroup", "dg-a-it")]));

        Assert.True(result.Succeeded);

        // Replacing rather than appending means the old reach is gone in the same commit.
        Assert.True(host.Decide("user-nino", "hr.employee.update", target: "emp-a-it-1").Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, host.Decide("user-nino", "hr.employee.update", target: "emp-a-finance-1").Reason);
    }

    [Fact]
    public void Several_rows_add_up_and_each_is_kept_as_configured()
    {
        using var host = new HrTestHost();

        var result = host.Handler<ConfigureAssignmentScopeHandler>().Handle(
            HrTestHost.Context(),
            Manager,
            new ConfigureAssignmentScopeCommand(
            [
                new ScopeRowRequest("DirectoryGroup", "dg-a-finance"),
                new ScopeRowRequest("Person", "emp-a-it-1")
            ]));

        Assert.True(result.Succeeded);
        Assert.Equal(2, result.Value!.Scopes.Count);

        var read = host.Handler<GetAssignmentScopeHandler>().Handle(HrTestHost.Context(), Manager).Value!;
        Assert.Contains(read.Scopes, scope => scope.Kind == "DirectoryGroup" && scope.Value == "dg-a-finance");
        Assert.Contains(read.Scopes, scope => scope.Kind == "Person" && scope.Value == "emp-a-it-1");

        Assert.True(host.Decide("user-nino", "hr.employee.update", target: "emp-a-finance-1").Allowed);
        Assert.True(host.Decide("user-nino", "hr.employee.update", target: "emp-a-it-1").Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, host.Decide("user-nino", "hr.employee.update", target: "emp-a-it-self").Reason);
    }

    [Fact]
    public void Removing_the_scope_narrows_the_assignment_to_nothing_and_leaves_unscoped_keys_alone()
    {
        using var host = new HrTestHost();

        Assert.True(host.Handler<RemoveAssignmentScopeHandler>().Handle(HrTestHost.Context(), Manager).Succeeded);

        // A scope-bearing permission with no row reaches nothing, per target and per collection.
        // The one non-scoped permission of the role still works, because it never consulted scope.
        Assert.Equal(DecisionReasonCodes.NoScopeRow, host.Decide("user-nino", "hr.employee.update", target: "emp-a-finance-1").Reason);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, host.Holds("user-nino", "hr.employee.list").Reason);
        Assert.True(host.Decide("user-nino", "hr.profile.read").Allowed);
        Assert.Empty(host.Handler<GetAssignmentScopeHandler>().Handle(HrTestHost.Context(), Manager).Value!.Scopes);
    }

    [Fact]
    public void Removing_a_scope_that_is_already_absent_is_idempotent_and_writes_no_audit()
    {
        using var host = new HrTestHost();
        var context = HrTestHost.Context();

        Assert.True(host.Handler<RemoveAssignmentScopeHandler>().Handle(context, Manager).Succeeded);
        var revision = host.Reader.GetCurrent().Revision;

        Assert.True(host.Handler<RemoveAssignmentScopeHandler>().Handle(context, Manager).Succeeded);

        Assert.Equal(revision, host.Reader.GetCurrent().Revision);
        Assert.Single(host.Reader.GetCurrent().AuditRecords, record => record.Action == "assignment.scope.removed" && record.EntityId == Manager);
    }

    [Fact]
    public void A_missing_reach_is_configured_but_not_effective()
    {
        // Tamar holds HR Manager through an assignment that was never given a reach.
        using var host = new HrTestHost();

        var access = host.Handler<GetUserAccessHandler>().Handle(HrTestHost.Context(), "user-tamar").Value!;

        Assert.Equal("allowed", access.Reason);
        Assert.Contains("hr.employee.update", access.ConfiguredPermissions);
        Assert.DoesNotContain("hr.employee.update", access.EffectivePermissions);
        Assert.Contains("hr.profile.read", access.EffectivePermissions);
        // The listing is a collection permission over the Person dimension: without a reach it is
        // configured and not effective, exactly like the per-employee keys.
        Assert.DoesNotContain("hr.employee.list", access.EffectivePermissions);
        Assert.Contains(access.IneffectivePermissions, permission =>
            permission.PermissionKey == "hr.employee.update" && permission.Reason == DecisionReasonCodes.NoScopeRow);
        Assert.Empty(Assert.Single(access.Assignments).Scopes);
    }

    [Fact]
    public void A_scope_row_pointing_into_another_organization_is_refused_and_changes_nothing()
    {
        using var host = new HrTestHost();
        var before = host.Reader.GetCurrent().Revision;

        var result = host.Handler<ConfigureAssignmentScopeHandler>().Handle(
            HrTestHost.Context(),
            Manager,
            new ConfigureAssignmentScopeCommand([new ScopeRowRequest("DirectoryGroup", "dg-b-finance")]));

        Assert.False(result.Succeeded);
        Assert.Equal(before, host.Reader.GetCurrent().Revision);
        Assert.True(host.Decide("user-nino", "hr.employee.update", target: "emp-a-finance-1").Allowed);
    }

    [Fact]
    public void A_scope_row_pointing_at_nothing_is_refused()
    {
        using var host = new HrTestHost();

        var result = host.Handler<ConfigureAssignmentScopeHandler>().Handle(
            HrTestHost.Context(),
            Manager,
            new ConfigureAssignmentScopeCommand([new ScopeRowRequest("Person", "emp-nowhere")]));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.InvariantViolated, result.ErrorCode);
    }

    [Fact]
    public void An_unsupported_scope_kind_is_refused()
    {
        using var host = new HrTestHost();

        var result = host.Handler<ConfigureAssignmentScopeHandler>().Handle(
            HrTestHost.Context(),
            Manager,
            new ConfigureAssignmentScopeCommand([new ScopeRowRequest("ManagerChain", "two_levels_up")]));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.ValidationFailed, result.ErrorCode);
        Assert.Contains("not supported", result.Message);
    }

    [Theory]
    [InlineData("Person", null)]
    [InlineData("Person", "")]
    [InlineData("DirectoryGroup", "   ")]
    [InlineData("Brand", null)]
    public void A_kind_that_names_an_entity_requires_a_value(string kind, string? value)
    {
        using var host = new HrTestHost();

        var result = host.Handler<ConfigureAssignmentScopeHandler>().Handle(
            HrTestHost.Context(),
            Manager,
            new ConfigureAssignmentScopeCommand([new ScopeRowRequest(kind, value)]));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.ValidationFailed, result.ErrorCode);
        Assert.Contains("requires a value", result.Message);
    }

    [Theory]
    [InlineData("Self", "emp-a-finance-1")]
    [InlineData("EveryoneInOrganization", "")]
    [InlineData("AllBrandsOfOrganization", "brand-a-1")]
    public void A_kind_that_takes_no_value_is_refused_when_given_one(string kind, string value)
    {
        // Dropping the value would store a broader reach than the caller asked for.
        using var host = new HrTestHost();

        var result = host.Handler<ConfigureAssignmentScopeHandler>().Handle(
            HrTestHost.Context(),
            Manager,
            new ConfigureAssignmentScopeCommand([new ScopeRowRequest(kind, value)]));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.ValidationFailed, result.ErrorCode);
        Assert.Contains("takes no value", result.Message);
    }

    [Fact]
    public void One_bad_row_refuses_the_whole_set()
    {
        using var host = new HrTestHost();

        var result = host.Handler<ConfigureAssignmentScopeHandler>().Handle(
            HrTestHost.Context(),
            Manager,
            new ConfigureAssignmentScopeCommand(
            [
                new ScopeRowRequest("DirectoryGroup", "dg-a-it"),
                new ScopeRowRequest("Person", null)
            ]));

        Assert.False(result.Succeeded);

        // Still Finance, exactly as before.
        Assert.True(host.Decide("user-nino", "hr.employee.update", target: "emp-a-finance-1").Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, host.Decide("user-nino", "hr.employee.update", target: "emp-a-it-1").Reason);
    }

    [Fact]
    public void Scope_cannot_be_configured_when_the_product_evaluates_none()
    {
        // HR declared as Standard RBAC in the configuration. The use case refuses rather than
        // storing rows the engine would never read.
        using var host = new HrTestHost(TestSeed.With(tables => tables with
        {
            Products = [.. tables.Products.Select(product => product.ProductId == "hr" ? product with { AuthorizationMode = AuthorizationMode.StandardRbac } : product)],
            AssignmentScopes = []
        }));

        var result = host.Handler<ConfigureAssignmentScopeHandler>().Handle(
            HrTestHost.Context(),
            Manager,
            new ConfigureAssignmentScopeCommand([new ScopeRowRequest("EveryoneInOrganization")]));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.ValidationFailed, result.ErrorCode);
        Assert.Contains("evaluates no scope", result.Message);
    }

    [Fact]
    public void An_unknown_or_foreign_assignment_has_no_scope_to_read_or_write()
    {
        using var host = new HrTestHost();
        var context = HrTestHost.Context();

        foreach (var assignment in new[] { "assignment-nope", "assignment-a-crm-operator", "assignment-b-hr-manager" })
        {
            Assert.Equal(OperationErrorCodes.NotFound, host.Handler<GetAssignmentScopeHandler>().Handle(context, assignment).ErrorCode);
            Assert.Equal(OperationErrorCodes.NotFound, host.Handler<ConfigureAssignmentScopeHandler>()
                .Handle(context, assignment, new ConfigureAssignmentScopeCommand([new ScopeRowRequest("Self")])).ErrorCode);
            Assert.Equal(OperationErrorCodes.NotFound, host.Handler<RemoveAssignmentScopeHandler>().Handle(context, assignment).ErrorCode);
        }
    }

    [Fact]
    public void Removing_the_assignment_removes_its_scope_rows_with_it()
    {
        using var host = new HrTestHost();

        Assert.NotEmpty(host.Reader.GetCurrent().GetAssignmentScopes(Manager));

        Assert.True(host.Handler<RemoveAssignmentHandler>().Handle(HrTestHost.Context(), "grp-a-hr-managers", "role-a-hr-manager").Succeeded);

        Assert.Empty(host.Reader.GetCurrent().GetAssignmentScopes(Manager));
        Assert.Equal(DecisionReasonCodes.NoGrant, host.Decide("user-nino", "hr.employee.update", target: "emp-a-finance-1").Reason);
    }

    [Fact]
    public void Deleting_the_group_removes_the_scope_rows_of_its_assignments()
    {
        using var host = new HrTestHost();

        Assert.True(host.Handler<DeleteGroupHandler>().Handle(HrTestHost.Context(), "grp-a-hr-managers").Succeeded);

        Assert.Empty(host.Reader.GetCurrent().GetAssignmentScopes(Manager));
        Assert.Empty(host.Reader.GetCurrent().GetAssignmentScopes("assignment-a-hr-brand-reporting"));
    }

    [Fact]
    public void Scope_management_needs_its_own_administrative_key()
    {
        // An administrator holding everything but access.scope.manage can read the reach and
        // cannot change it.
        using var host = new HrTestHost(TestSeed.With(tables => tables with
        {
            RolePermissions = [.. tables.RolePermissions.Where(link => !(link.RoleId == "role-a-access-admin" && link.PermissionKey == "access.scope.manage"))]
        }));
        var context = HrTestHost.Context();

        Assert.True(host.Handler<GetAssignmentScopeHandler>().Handle(context, Manager).Succeeded);

        var configure = host.Handler<ConfigureAssignmentScopeHandler>().Handle(context, Manager, new ConfigureAssignmentScopeCommand([new ScopeRowRequest("Self")]));
        var remove = host.Handler<RemoveAssignmentScopeHandler>().Handle(context, Manager);

        Assert.Equal(OperationErrorCodes.Forbidden, configure.ErrorCode);
        Assert.Equal(OperationErrorCodes.Forbidden, remove.ErrorCode);
        Assert.True(host.Decide("user-nino", "hr.employee.update", target: "emp-a-finance-1").Allowed);
    }

    [Fact]
    public void An_administrator_cannot_change_the_reach_of_a_group_they_are_in()
    {
        using var host = new HrTestHost(TestSeed.With(tables => tables with
        {
            GroupMemberships = [.. tables.GroupMemberships, new GroupMembership("mem-keti-a", "grp-a-hr-managers")]
        }));

        var result = host.Handler<ConfigureAssignmentScopeHandler>().Handle(
            HrTestHost.Context(),
            Manager,
            new ConfigureAssignmentScopeCommand([new ScopeRowRequest("EveryoneInOrganization")]));

        Assert.Equal(OperationErrorCodes.Forbidden, result.ErrorCode);
    }
}
