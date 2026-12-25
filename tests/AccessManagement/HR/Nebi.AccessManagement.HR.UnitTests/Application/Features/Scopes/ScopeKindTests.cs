using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.HR.Core.Application.Features.Scopes.ConfigureAssignmentScope;
using Nebi.AccessManagement.HR.Infrastructure.Integrations;
using Nebi.AccessManagement.HR.UnitTests.Fixtures;
using Nebi.Authorization.Common.Errors;

namespace Nebi.AccessManagement.HR.UnitTests.Application.Features.Scopes;

/// <summary>
/// Every scope kind HR declares, configured through HR's own use case and evaluated by the engine.
/// </summary>
/// <remarks>
/// The directory group <em>types</em> (a unit, a unit with its descendants, an arbitrary group) are
/// not scope kinds. They are three prepared groups named by the one DirectoryGroup kind, and the
/// directory decided what each contains; the engine never walks a hierarchy.
/// </remarks>
public class ScopeKindTests
{
    private const string Manager = "assignment-a-hr-manager";

    [Fact]
    public void HR_declares_exactly_the_six_kinds_the_engine_knows()
    {
        Assert.Equal(Enum.GetValues<ScopeKind>().ToHashSet(), new HrScopeIntegration().SupportedScopeKinds.ToHashSet());
        Assert.DoesNotContain("HolderGroup", Enum.GetNames<ScopeKind>());
    }

    [Theory]
    [InlineData("Person", "emp-a-it-1", "emp-a-it-1", "emp-a-it-self")]
    [InlineData("DirectoryGroup", "dg-a-it", "emp-a-it-self", "emp-a-finance-1")]
    [InlineData("DirectoryGroup", "dg-a-engineering", "emp-a-eng-lead", "emp-a-platform-1")]
    [InlineData("DirectoryGroup", "dg-a-engineering-tree", "emp-a-platform-1", "emp-a-finance-1")]
    [InlineData("DirectoryGroup", "dg-a-leadership", "emp-a-it-1", "emp-a-eng-1")]
    public void A_configured_reach_admits_what_it_names_and_nothing_else(string kind, string value, string inside, string outside)
    {
        using var host = new HrTestHost();

        Assert.True(host.Handler<ConfigureAssignmentScopeHandler>().Handle(
            HrTestHost.Context(), Manager, new ConfigureAssignmentScopeCommand([new ScopeRowRequest(kind, value)])).Succeeded);

        Assert.True(host.Decide("user-nino", "hr.employee.update", target: inside).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, host.Decide("user-nino", "hr.employee.update", target: outside).Reason);
    }

    [Fact]
    public void EveryoneInOrganization_reaches_every_employee_of_the_organization_and_no_other()
    {
        using var host = new HrTestHost();

        Assert.True(host.Handler<ConfigureAssignmentScopeHandler>().Handle(
            HrTestHost.Context(), Manager, new ConfigureAssignmentScopeCommand([new ScopeRowRequest("EveryoneInOrganization")])).Succeeded);

        foreach (var employee in new[] { "emp-a-finance-1", "emp-a-it-1", "emp-a-eng-1", "emp-a-platform-1" })
        {
            Assert.True(host.Decide("user-nino", "hr.employee.update", target: employee).Allowed);
        }

        Assert.False(host.Decide("user-nino", "hr.employee.update", target: "emp-b-finance-1").Allowed);
    }

    [Fact]
    public void Self_reaches_only_the_employee_linked_to_the_asker()
    {
        // Ilia's account is linked to emp-a-it-self.
        using var host = new HrTestHost();

        Assert.True(host.Decide("user-ilia", "hr.employee.read", target: "emp-a-it-self").Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, host.Decide("user-ilia", "hr.employee.read", target: "emp-a-it-1").Reason);
    }

    [Fact]
    public void A_missing_or_unknown_target_is_refused_for_a_scope_bearing_key()
    {
        using var host = new HrTestHost();

        Assert.Equal(DecisionReasonCodes.TargetMissing, host.Decide("user-nino", "hr.employee.update").Reason);
        Assert.False(host.Decide("user-nino", "hr.employee.update", target: "emp-nowhere").Allowed);
    }

    [Fact]
    public void A_target_of_another_organization_is_outside_every_reach_of_this_one()
    {
        using var host = new HrTestHost();

        Assert.True(host.Handler<ConfigureAssignmentScopeHandler>().Handle(
            HrTestHost.Context(), Manager, new ConfigureAssignmentScopeCommand([new ScopeRowRequest("EveryoneInOrganization")])).Succeeded);

        Assert.False(host.Decide("user-nino", "hr.employee.update", target: "emp-b-finance-1").Allowed);
    }

    [Fact]
    public void An_unscoped_key_never_consults_the_reach_and_a_collection_key_always_does()
    {
        // Nino and Tamar hold the same HR Manager role; only Nino's assignment has a reach.
        // hr.profile.read declares no dimension and works for both. hr.employee.list is a
        // collection permission over the Person dimension: Nino lists Finance, Tamar lists nobody.
        using var host = new HrTestHost();

        Assert.True(host.Decide("user-nino", "hr.profile.read").Allowed);
        Assert.True(host.Decide("user-tamar", "hr.profile.read").Allowed);
        Assert.True(host.Holds("user-nino", "hr.employee.list").Allowed);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, host.Holds("user-tamar", "hr.employee.list").Reason);
    }

    [Fact]
    public void Directory_membership_changes_change_the_reach_without_any_scope_change()
    {
        // The reach names dg-a-finance. Moving emp-a-it-1 into Finance in the directory moves it
        // into reach; nothing about the assignment changes.
        using var host = new HrTestHost(TestSeed.With(tables => tables with
        {
            DirectoryGroupMembers = [.. tables.DirectoryGroupMembers, new DirectoryGroupMember("dg-a-finance", "emp-a-it-1")]
        }));

        Assert.True(host.Decide("user-nino", "hr.employee.update", target: "emp-a-it-1").Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, host.Decide("user-nino", "hr.employee.update", target: "emp-a-it-self").Reason);
    }

    [Fact]
    public void An_allowed_collection_decision_does_not_mean_every_resource_is_in_reach()
    {
        // The collection question answers with Nino's reach, Finance. Whether one employee is in
        // that reach is still the per-employee decision, which the next two decisions show.
        using var host = new HrTestHost();

        Assert.True(host.Holds("user-nino", "hr.employee.list").Allowed);
        Assert.True(host.Decide("user-nino", "hr.employee.read", target: "emp-a-finance-1").Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, host.Decide("user-nino", "hr.employee.read", target: "emp-a-it-1").Reason);
    }
}
