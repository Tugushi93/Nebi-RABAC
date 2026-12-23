using Nebi.AccessManagement.Core.Domain;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Services;
using Nebi.AccessManagement.Core.PublicContracts;
using Nebi.AccessManagement.Infrastructure.Seed;

namespace Nebi.AccessManagement.UnitTests.Persistence;

/// <summary>
/// The invariants that take the place of foreign keys.
/// </summary>
/// <remarks>
/// Migrated from the mock service seed tests and extended with the isolation rules the module now
/// enforces when configuration is created or changed.
/// </remarks>
public class SeedIntegrityTests
{
    [Fact]
    public void The_shipped_seed_is_internally_consistent()
        => Assert.Empty(Validate(AccessConfigurationSeed.Create()));

    [Fact]
    public void The_seed_builds_a_store()
    {
        using var host = new AccessManagementTestHost();

        Assert.NotNull(host.Reader.GetCurrent());
        Assert.Equal(1, host.Reader.GetCurrent().Revision);
    }

    [Fact]
    public void A_mistyped_reference_is_refused()
    {
        var tables = AccessConfigurationSeed.Create();
        var errors = Validate(tables with
        {
            UserGroups = [.. tables.UserGroups, new UserGroup("user-nino", "grp-that-does-not-exist")]
        });

        Assert.Contains(errors, error => error.Contains("grp-that-does-not-exist"));
    }

    [Fact]
    public void A_group_and_role_from_different_products_cannot_be_joined()
    {
        // Otherwise a role of one product would be granted through a group of another, which is
        // exactly the leak the product dimension exists to prevent.
        var tables = AccessConfigurationSeed.Create();
        var errors = Validate(tables with
        {
            GroupRoles = [.. tables.GroupRoles, new GroupRole("grant-crossed", "grp-a-crm-admins", "role-a-hr-manager")]
        });

        Assert.Contains(errors, error => error.Contains("belongs to product"));
    }

    [Fact]
    public void A_permission_of_another_product_cannot_be_attached_to_a_role()
    {
        var tables = AccessConfigurationSeed.Create();
        var errors = Validate(tables with
        {
            RolePermissions = [.. tables.RolePermissions, new RolePermission("role-a-crm-operator", "hr.employee.read")]
        });

        Assert.Contains(errors, error => error.Contains("belongs to product"));
    }

    [Fact]
    public void A_user_cannot_be_placed_in_a_group_of_an_organization_they_do_not_belong_to()
    {
        // Mariam belongs to org-b only; grp-a-hr-viewers belongs to org-a.
        var tables = AccessConfigurationSeed.Create();
        var errors = Validate(tables with
        {
            UserGroups = [.. tables.UserGroups, new UserGroup("user-mariam", "grp-a-hr-viewers")]
        });

        Assert.Contains(errors, error => error.Contains("no active membership of organization"));
    }

    [Fact]
    public void A_scope_row_cannot_point_outside_the_organization_of_its_grant()
    {
        // dg-b-finance belongs to org-b; grant-a-hr-manager belongs to org-a.
        var tables = AccessConfigurationSeed.Create();
        var errors = Validate(tables with
        {
            ScopeAssignments =
            [
                .. tables.ScopeAssignments,
                new ScopeAssignment("scope-crossed", "grant-a-hr-manager", ScopeKind.DirectoryGroup, "dg-b-finance")
            ]
        });

        Assert.Contains(errors, error => error.Contains("belongs to organization"));
    }

    [Fact]
    public void A_scope_row_pointing_at_nothing_is_refused()
    {
        var tables = AccessConfigurationSeed.Create();
        var errors = Validate(tables with
        {
            ScopeAssignments =
            [
                .. tables.ScopeAssignments,
                new ScopeAssignment("scope-bad", "grant-a-hr-manager", ScopeKind.DirectoryGroup, "dg-nowhere")
            ]
        });

        Assert.Contains(errors, error => error.Contains("dg-nowhere"));
    }

    [Fact]
    public void A_scope_kind_that_takes_no_value_is_refused_when_given_one()
    {
        var tables = AccessConfigurationSeed.Create();
        var errors = Validate(tables with
        {
            ScopeAssignments =
            [
                .. tables.ScopeAssignments,
                new ScopeAssignment("scope-bad", "grant-a-hr-manager", ScopeKind.Self, "something")
            ]
        });

        Assert.Contains(errors, error => error.Contains("takes no value"));
    }

    [Fact]
    public void The_same_role_cannot_be_assigned_to_one_group_twice()
    {
        var tables = AccessConfigurationSeed.Create();
        var errors = Validate(tables with
        {
            GroupRoles = [.. tables.GroupRoles, new GroupRole("grant-duplicate", "grp-a-hr-managers", "role-a-hr-manager")]
        });

        Assert.Contains(errors, error => error.Contains("already assigned"));
    }

    [Fact]
    public void Grants_are_only_returned_for_the_organization_and_product_asked_about()
    {
        using var host = new AccessManagementTestHost();
        var view = host.Reader.GetCurrent();

        // Dato is a CRM Administrator in both organizations. Each query returns only its own.
        Assert.All(view.GetGrants("user-dato", "org-a", "crm"), grant => Assert.Equal("org-a", grant.OrganizationId));
        Assert.All(view.GetGrants("user-dato", "org-b", "crm"), grant => Assert.Equal("org-b", grant.OrganizationId));
        Assert.Empty(view.GetGrants("user-dato", "org-a", "hr"));
    }

    [Fact]
    public void Every_scope_kind_the_engine_supports_is_exercised_by_the_seed()
    {
        // A kind the engine supports but no seed row uses is a code path no test covers.
        var kinds = AccessConfigurationSeed.Create().ScopeAssignments.Select(scope => scope.Kind).ToHashSet();

        Assert.Equal(Enum.GetValues<ScopeKind>().ToHashSet(), kinds);
    }

    private static IReadOnlyList<string> Validate(AccessConfigurationTables tables)
        => AccessConfigurationValidator.Validate(new AccessConfigurationDraft(tables));
}
