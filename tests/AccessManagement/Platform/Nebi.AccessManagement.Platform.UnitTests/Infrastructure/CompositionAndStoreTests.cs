using EntityStatus = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.Platform.Core.Application.Integrations;
using Nebi.AccessManagement.Platform.UnitTests.Fixtures;

namespace Nebi.AccessManagement.Platform.UnitTests.Infrastructure;

/// <summary>
/// The platform's own infrastructure: the startup check that the configuration and the registered
/// modules agree, and the one store every module commits through.
/// </summary>
public class CompositionAndStoreTests
{
    // ---- startup validation --------------------------------------------------------------------

    [Fact]
    public void A_deployment_whose_modules_and_configuration_agree_starts()
    {
        using var host = new PlatformTestHost();

        host.Handler<ProductIntegrationStartupValidator>().Validate();
    }

    [Fact]
    public void A_ScopedRbac_product_whose_module_was_forgotten_refuses_to_start()
    {
        // Without this, a platform that happily starts with Alpha configured and Alpha unregistered
        // is a platform where every scope-bearing Alpha decision quietly answers no_scope_row,
        // which is Scoped RBAC silently behaving as Standard RBAC.
        using var host = new PlatformTestHost(registerScopedProductIntegration: false);

        var error = Assert.Throws<InvalidOperationException>(() => host.Handler<ProductIntegrationStartupValidator>().Validate());

        Assert.Contains(TestProducts.Scoped, error.Message);
        Assert.Contains(nameof(AuthorizationMode.ScopedRbac), error.Message);
    }

    [Fact]
    public void A_ScopedRbac_product_no_organization_has_does_not_block_startup()
    {
        // A catalogued product nobody has been given is not a misconfiguration.
        using var host = new PlatformTestHost(
            TestSeed.With(tables => tables with { OrganizationProducts = [.. tables.OrganizationProducts.Where(row => row.ProductId != TestProducts.Scoped)] }),
            registerScopedProductIntegration: false);

        host.Handler<ProductIntegrationStartupValidator>().Validate();
    }

    [Fact]
    public void A_registered_module_whose_catalogue_is_missing_from_the_configuration_refuses_to_start()
    {
        using var host = new PlatformTestHost(TestSeed.With(tables => tables with
        {
            Permissions = [.. tables.Permissions.Where(permission => permission.PermissionKey != TestProducts.StandardPermission)],
            RoleTemplates = [.. tables.RoleTemplates.Where(template => template.TemplateRoleId != TestProducts.ScopedTemplate)]
        }));

        var error = Assert.Throws<InvalidOperationException>(() => host.Handler<ProductIntegrationStartupValidator>().Validate());

        Assert.Contains(TestProducts.StandardPermission, error.Message);
        Assert.Contains(TestProducts.ScopedTemplate, error.Message);
    }

    [Fact]
    public void The_registry_knows_only_what_was_registered()
    {
        using var host = new PlatformTestHost();
        var registry = host.Handler<ProductIntegrationRegistry>();

        Assert.Equal(6, registry.SupportedScopeKinds(TestProducts.Scoped).Count);
        Assert.Empty(registry.SupportedScopeKinds(TestProducts.Standard));
        Assert.Empty(registry.SupportedScopeKinds("nope"));
    }

    // ---- the store ----------------------------------------------------------------------------

    [Fact]
    public void The_seed_builds_a_store_at_revision_one()
    {
        using var host = new PlatformTestHost();

        Assert.Equal(1, host.Reader.GetCurrent().Revision);
        Assert.Contains(host.Reader.GetCurrent().Products, product => product.ProductId == TestProducts.Scoped);
    }

    [Fact]
    public void A_held_view_does_not_change_when_a_commit_lands()
    {
        using var host = new PlatformTestHost();
        var before = host.Reader.GetCurrent();

        Assert.True(host.Store.Commit(Context(), draft =>
        {
            draft.Groups.Add(new Group("grp-x", "X", TestProducts.Standard, "org-a"));
            return MutationOutcome.Changed(new AuditEntry("test", nameof(Group), "grp-x"));
        }).Succeeded);

        Assert.Null(before.FindGroup("grp-x"));
        Assert.NotNull(host.Reader.GetCurrent().FindGroup("grp-x"));
        Assert.Equal(before.Revision + 1, host.Reader.GetCurrent().Revision);
    }

    [Fact]
    public async Task Concurrent_commits_all_apply_and_none_is_lost()
    {
        using var host = new PlatformTestHost();
        const int count = 40;

        await Task.WhenAll(Enumerable.Range(0, count).Select(index => Task.Run(() => host.Store.Commit(Context(), draft =>
        {
            draft.Groups.Add(new Group($"grp-{index}", $"Group {index}", TestProducts.Standard, "org-a"));
            return MutationOutcome.Changed(new AuditEntry("test", nameof(Group), $"grp-{index}"));
        }))));

        var view = host.Reader.GetCurrent();
        Assert.All(Enumerable.Range(0, count), index => Assert.NotNull(view.FindGroup($"grp-{index}")));
        Assert.Equal(1 + count, view.Revision);
        Assert.Equal(count, view.AuditRecords.Count(record => record.Action == "test"));
    }

    [Fact]
    public void A_commit_that_breaks_an_invariant_is_refused_and_publishes_nothing()
    {
        using var host = new PlatformTestHost();
        var before = host.Reader.GetCurrent();

        var result = host.Store.Commit(Context(), draft =>
        {
            // A role of one product assigned to a group of another: the validator refuses the
            // whole draft, whichever module produced it.
            draft.Assignments.Add(new Assignment("assignment-crossed", "org-a", "grp-a-beta-readers", "role-a-alpha-reader"));
            return MutationOutcome.Changed(new AuditEntry("test", nameof(Assignment), "assignment-crossed"));
        });

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.InvariantViolated, result.ErrorCode);
        Assert.Same(before, host.Reader.GetCurrent());
    }

    [Fact]
    public void A_rejected_mutation_is_reported_as_the_use_case_reported_it()
    {
        using var host = new PlatformTestHost();

        var result = host.Store.Commit(Context(), _ => MutationOutcome.Rejected(OperationResult.NotFound("Thing", "x")));

        Assert.Equal(OperationErrorCodes.NotFound, result.ErrorCode);
        Assert.Equal(1, host.Reader.GetCurrent().Revision);
    }

    [Fact]
    public void The_configuration_and_its_audit_record_are_published_together_and_the_engine_sees_them()
    {
        using var host = new PlatformTestHost();

        Assert.True(host.Decide("user-nino", TestProducts.Standard, TestProducts.StandardPermission).Allowed);

        Assert.True(host.Store.Commit(Context(), draft =>
        {
            draft.GroupMemberships.RemoveAll(link => link.GroupId == "grp-a-beta-readers");
            return MutationOutcome.Changed(new AuditEntry("test.removed", nameof(GroupMembership), "grp-a-beta-readers"));
        }).Succeeded);

        var view = host.Reader.GetCurrent();
        Assert.Empty(view.GetGroupMembers("grp-a-beta-readers"));
        Assert.Contains(view.AuditRecords, record => record.Action == "test.removed");
        Assert.False(host.Decide("user-nino", TestProducts.Standard, TestProducts.StandardPermission).Allowed);
    }

    [Fact]
    public void A_disabled_membership_in_the_configuration_is_not_active_membership()
    {
        using var host = new PlatformTestHost(TestSeed.With(tables => tables with
        {
            OrganizationMemberships = [.. tables.OrganizationMemberships.Select(membership => membership.MembershipId == "mem-nino-a" ? membership with { Status = EntityStatus.Disabled } : membership)]
        }));

        Assert.False(host.Reader.GetCurrent().IsActiveMember("user-nino", "org-a"));
        Assert.False(host.Decide("user-nino", TestProducts.Standard, TestProducts.StandardPermission).Allowed);
    }

    private static CommitContext Context() => new(PlatformTestHost.PlatformAdministrator, TestProducts.Standard, "org-a", "corr");
}
