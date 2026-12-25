using EntityStatus = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus;
using ScopeKind = Nebi.AccessManagement.MockData.Domain.Entities.ScopeKind;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nebi.AccessManagement.MockData.Domain;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core;
using Nebi.AccessManagement.Platform.Core.Application.Integrations;
using Nebi.AccessManagement.Platform.Infrastructure;
using Nebi.AccessManagement.Platform.Infrastructure.Persistence;
using Nebi.Api.Composition;

namespace Nebi.Api.IntegrationTests.Seed;

/// <summary>
/// The shipped development seed, composed the way the host composes it, and the invariants that
/// take the place of foreign keys.
/// </summary>
/// <remarks>
/// <para>
/// No single library owns the whole seed any more: the platform contributes its own rows and each
/// product contributes its own, and the host is where they meet. That makes the composed seed a
/// property of the deployment, so it is checked here, in the deployment's test project, against
/// exactly the contributions the host registers.
/// </para>
/// <para>
/// The invariant checks mutate the composed seed one row at a time and expect the validator to
/// name the row. They use rows from more than one product on purpose: the rules that stop a role
/// of one product being granted through a group of another are only meaningful over a
/// configuration that has both.
/// </para>
/// </remarks>
public class SeedIntegrityTests
{
    [Fact]
    public void The_shipped_seed_is_internally_consistent()
        => Assert.Empty(Validate(Shipped()));

    [Fact]
    public void The_shipped_seed_contains_every_product_the_host_registers()
    {
        var seed = Shipped();
        var products = seed.Products.ToDictionary(product => product.ProductId, StringComparer.Ordinal);

        // Every registered product, plus the two the platform seeds itself: the administrative
        // product, and a platform-wide disabled one for the product_inactive decisions.
        Assert.Equal(["chat", "crm", "hr", "tikito"], Contributions().Select(contribution => Assert.Single(contribution.Tables.Products).ProductId).OrderBy(id => id, StringComparer.Ordinal));
        Assert.Equal(["access", "chat", "crm", "hr", "legacy", "tikito"], products.Keys.OrderBy(id => id, StringComparer.Ordinal));
        Assert.Equal(EntityStatus.Active, products["access"].Status);
        Assert.Equal(EntityStatus.Disabled, products["legacy"].Status);

        Assert.Contains(seed.Organizations, organization => organization.OrganizationId == "org-a");
        Assert.Contains(seed.Organizations, organization => organization.OrganizationId == "org-b");
    }

    [Fact]
    public void The_seed_builds_a_store_at_revision_one()
    {
        using var provider = Compose(Shipped());

        var view = provider.GetRequiredService<IAccessConfigurationReader>().GetCurrent();

        Assert.Equal(1, view.Revision);
        Assert.Equal(Shipped().Products.Count, view.Products.Count);
    }

    [Fact]
    public void A_mistyped_group_reference_is_refused()
    {
        // A real membership, a group that does not exist. The membership has to be real for this
        // to reach the group check at all; otherwise the missing membership is what gets reported.
        var tables = Shipped();
        var errors = Validate(tables with
        {
            GroupMemberships = [.. tables.GroupMemberships, new GroupMembership("mem-nino-a", "grp-that-does-not-exist")]
        });

        Assert.Contains(errors, error => error.Contains("references group 'grp-that-does-not-exist', which does not exist"));
    }

    [Fact]
    public void A_mistyped_membership_reference_is_refused()
    {
        var tables = Shipped();
        var errors = Validate(tables with
        {
            GroupMemberships = [.. tables.GroupMemberships, new GroupMembership("mem-nobody", "grp-a-hr-managers")]
        });

        Assert.Contains(errors, error => error.Contains("references organization membership 'mem-nobody', which does not exist"));
    }

    [Fact]
    public void A_user_cannot_hold_two_memberships_of_one_organization()
    {
        var tables = Shipped();
        var errors = Validate(tables with
        {
            OrganizationMemberships =
            [
                .. tables.OrganizationMemberships,
                new OrganizationMembership("mem-nino-a-again", "user-nino", "org-a", EntityStatus.Active)
            ]
        });

        Assert.Contains(errors, error => error.Contains("already has a membership of organization 'org-a'"));
    }

    [Fact]
    public void An_assignment_must_agree_with_its_group_about_the_organization()
    {
        // The assignment says org-b; its group belongs to org-a. The assignment is what gives
        // access, so this is the row that must not be allowed to disagree with itself.
        var tables = Shipped();
        var errors = Validate(tables with
        {
            Assignments = [.. tables.Assignments, new Assignment("assignment-wrong-org", "org-b", "grp-a-hr-viewers", "role-a-hr-viewer")]
        });

        Assert.Contains(
            errors,
            error => error.Contains("the assignment belongs to organization 'org-b'") &&
                     error.Contains("group belongs to organization 'org-a'"));
    }

    [Fact]
    public void A_group_and_role_from_different_products_cannot_be_joined()
    {
        // Otherwise a role of one product would be granted through a group of another, which is
        // exactly the leak the product dimension exists to prevent.
        var tables = Shipped();
        var errors = Validate(tables with
        {
            Assignments = [.. tables.Assignments, new Assignment("assignment-crossed", "org-a", "grp-a-crm-admins", "role-a-hr-manager")]
        });

        Assert.Contains(errors, error => error.Contains("belongs to product"));
    }

    [Fact]
    public void A_permission_of_another_product_cannot_be_attached_to_a_role()
    {
        var tables = Shipped();
        var errors = Validate(tables with
        {
            RolePermissions = [.. tables.RolePermissions, new RolePermission("role-a-crm-operator", "hr.employee.read")]
        });

        Assert.Contains(errors, error => error.Contains("belongs to product"));
    }

    [Fact]
    public void A_user_cannot_be_placed_in_a_group_of_an_organization_they_do_not_belong_to()
    {
        // Mariam's membership belongs to org-b; grp-a-hr-viewers belongs to org-a. Because group
        // membership references the organization membership rather than the user, both
        // organizations are present on the relationship and the mismatch is direct.
        var tables = Shipped();
        var errors = Validate(tables with
        {
            GroupMemberships = [.. tables.GroupMemberships, new GroupMembership("mem-mariam-b", "grp-a-hr-viewers")]
        });

        Assert.Contains(
            errors,
            error => error.Contains("the membership belongs to organization 'org-b'") &&
                     error.Contains("group belongs to organization 'org-a'"));
    }

    [Fact]
    public void A_scope_row_cannot_point_outside_the_organization_of_its_assignment()
    {
        // dg-b-finance belongs to org-b; assignment-a-hr-manager belongs to org-a.
        var tables = Shipped();
        var errors = Validate(tables with
        {
            AssignmentScopes =
            [
                .. tables.AssignmentScopes,
                new AssignmentScope("scope-crossed", "assignment-a-hr-manager", ScopeKind.DirectoryGroup, "dg-b-finance")
            ]
        });

        Assert.Contains(errors, error => error.Contains("belongs to organization"));
    }

    [Fact]
    public void A_scope_row_pointing_at_nothing_is_refused()
    {
        var tables = Shipped();
        var errors = Validate(tables with
        {
            AssignmentScopes =
            [
                .. tables.AssignmentScopes,
                new AssignmentScope("scope-bad", "assignment-a-hr-manager", ScopeKind.DirectoryGroup, "dg-nowhere")
            ]
        });

        Assert.Contains(errors, error => error.Contains("dg-nowhere"));
    }

    [Fact]
    public void A_scope_kind_that_takes_no_value_is_refused_when_given_one()
    {
        var tables = Shipped();
        var errors = Validate(tables with
        {
            AssignmentScopes =
            [
                .. tables.AssignmentScopes,
                new AssignmentScope("scope-bad", "assignment-a-hr-manager", ScopeKind.Self, "something")
            ]
        });

        Assert.Contains(errors, error => error.Contains("takes no value"));
    }

    [Fact]
    public void The_same_role_cannot_be_assigned_to_one_group_twice()
    {
        var tables = Shipped();
        var errors = Validate(tables with
        {
            Assignments = [.. tables.Assignments, new Assignment("assignment-duplicate", "org-a", "grp-a-hr-managers", "role-a-hr-manager")]
        });

        Assert.Contains(errors, error => error.Contains("already assigned"));
    }

    [Fact]
    public void Assignments_are_only_returned_for_the_organization_and_product_asked_about()
    {
        using var provider = Compose(Shipped());
        var view = provider.GetRequiredService<IAccessConfigurationReader>().GetCurrent();

        // Dato is a CRM Administrator in both organizations. Each query returns only its own.
        Assert.NotEmpty(view.GetAssignments("user-dato", "org-a", "crm"));
        Assert.NotEmpty(view.GetAssignments("user-dato", "org-b", "crm"));
        Assert.All(view.GetAssignments("user-dato", "org-a", "crm"), assignment => Assert.Equal("org-a", assignment.OrganizationId));
        Assert.All(view.GetAssignments("user-dato", "org-b", "crm"), assignment => Assert.Equal("org-b", assignment.OrganizationId));
        Assert.Empty(view.GetAssignments("user-dato", "org-a", "hr"));
    }

    [Fact]
    public void Every_scope_kind_the_engine_supports_is_exercised_by_the_seed()
    {
        // A kind the engine supports but no seed row uses is a code path no test covers.
        var kinds = Shipped().AssignmentScopes.Select(scope => scope.Kind).ToHashSet();

        Assert.Equal(Enum.GetValues<ScopeKind>().ToHashSet(), kinds);
    }

    [Fact]
    public void Every_product_seed_contribution_names_only_its_own_product()
    {
        // A product's seed is its own rows. One that quietly carried rows of another product
        // would make the composed seed depend on which products happened to be registered.
        foreach (var contribution in Contributions())
        {
            var productIds = contribution.Tables.Products.Select(product => product.ProductId).ToArray();
            var productId = Assert.Single(productIds);

            Assert.All(contribution.Tables.Permissions, permission => Assert.Equal(productId, permission.ProductId));
            Assert.All(contribution.Tables.RoleTemplates, template => Assert.Equal(productId, template.ProductId));
            Assert.All(contribution.Tables.Roles, role => Assert.Equal(productId, role.ProductId));
            Assert.All(contribution.Tables.Groups, group => Assert.Equal(productId, group.ProductId));
            Assert.All(contribution.Tables.OrganizationProducts, row => Assert.Equal(productId, row.ProductId));
            Assert.All(contribution.Tables.OrganizationProductBrands, row => Assert.Equal(productId, row.ProductId));

            // Brands are platform rows; a product contributes availability rows and never a brand.
            Assert.Empty(contribution.Tables.Brands);
        }
    }

    [Fact]
    public void Every_brand_availability_row_names_a_platform_brand_of_the_same_organization()
    {
        var seed = Shipped();
        var brands = seed.Brands.ToDictionary(brand => brand.BrandId, StringComparer.Ordinal);

        Assert.NotEmpty(seed.OrganizationProductBrands);
        Assert.All(seed.OrganizationProductBrands, link =>
        {
            Assert.True(brands.TryGetValue(link.BrandId, out var brand), $"{link.BrandId} is not a platform brand.");
            Assert.Equal(brand!.OrganizationId, link.OrganizationId);
        });
    }

    [Fact]
    public void A_brand_availability_row_for_another_organizations_brand_is_refused()
    {
        var tables = Shipped();
        var errors = Validate(tables with
        {
            OrganizationProductBrands = [.. tables.OrganizationProductBrands, new OrganizationProductBrand("org-a", "tikito", "brand-b-1", EntityStatus.Active)]
        });

        Assert.Contains(errors, error => error.Contains("brand-b-1") && error.Contains("belongs to organization"));
    }

    // ---- helpers ---------------------------------------------------------------------------------

    /// <summary>The seed contributions exactly as the host registers them.</summary>
    private static IReadOnlyList<IAccessConfigurationSeedContribution> Contributions()
    {
        var services = new ServiceCollection();
        services.AddProductIntegrations();

        using var provider = services.BuildServiceProvider();

        return [.. provider.GetServices<IAccessConfigurationSeedContribution>()];
    }

    // ---- HR directory group organization ownership (requirement 16) -------------------------------

    [Fact]
    public void A_directory_group_of_an_organization_that_does_not_exist_is_refused()
    {
        var tables = Shipped();
        var errors = Validate(tables with
        {
            DirectoryGroups = [.. tables.DirectoryGroups, new DirectoryGroup("dg-orphan", "org-nowhere", "Orphan", DirectoryGroupKind.OrganizationalUnit)]
        });

        Assert.Contains(errors, error => error.Contains("DirectoryGroup(dg-orphan)") && error.Contains("org-nowhere"));
    }

    [Fact]
    public void A_directory_group_cannot_contain_an_employee_of_another_organization()
    {
        // dg-b-finance belongs to org-b; emp-a-finance-1 belongs to org-a.
        var tables = Shipped();
        var errors = Validate(tables with
        {
            DirectoryGroupMembers = [.. tables.DirectoryGroupMembers, new DirectoryGroupMember("dg-b-finance", "emp-a-finance-1")]
        });

        Assert.Contains(errors, error =>
            error.Contains("DirectoryGroupMember(emp-a-finance-1 in dg-b-finance)") &&
            error.Contains("belongs to organization 'org-a'") &&
            error.Contains("directory group belongs to 'org-b'"));
    }

    [Fact]
    public void A_directory_group_member_naming_a_group_or_an_employee_that_does_not_exist_is_refused()
    {
        var tables = Shipped();

        var missingGroup = Validate(tables with { DirectoryGroupMembers = [.. tables.DirectoryGroupMembers, new DirectoryGroupMember("dg-nowhere", "emp-a-finance-1")] });
        Assert.Contains(missingGroup, error => error.Contains("dg-nowhere") && error.Contains("does not exist"));

        var missingEmployee = Validate(tables with { DirectoryGroupMembers = [.. tables.DirectoryGroupMembers, new DirectoryGroupMember("dg-a-finance", "emp-nobody")] });
        Assert.Contains(missingEmployee, error => error.Contains("emp-nobody") && error.Contains("does not exist"));
    }

    [Fact]
    public void A_directory_group_scope_row_of_an_assignment_in_another_organization_is_refused_for_every_organization_pair()
    {
        // org-a assignment naming org-b's group, and org-b assignment naming org-a's group.
        var tables = Shipped();

        var aNamesB = Validate(tables with { AssignmentScopes = [.. tables.AssignmentScopes, new AssignmentScope("scope-x1", "assignment-a-hr-manager", ScopeKind.DirectoryGroup, "dg-b-finance")] });
        Assert.Contains(aNamesB, error => error.Contains("dg-b-finance") && error.Contains("belongs to organization 'org-b'"));

        var bNamesA = Validate(tables with { AssignmentScopes = [.. tables.AssignmentScopes, new AssignmentScope("scope-x2", "assignment-b-hr-manager", ScopeKind.DirectoryGroup, "dg-a-finance")] });
        Assert.Contains(bNamesA, error => error.Contains("dg-a-finance") && error.Contains("belongs to organization 'org-a'"));
    }

    [Fact]
    public void Every_shipped_directory_group_and_every_member_and_every_scope_row_is_owned_by_one_organization()
    {
        var tables = Shipped();
        var groups = tables.DirectoryGroups.ToDictionary(group => group.DirectoryGroupId, StringComparer.OrdinalIgnoreCase);
        var employees = tables.Employees.ToDictionary(employee => employee.EmployeeId, StringComparer.OrdinalIgnoreCase);
        var organizations = tables.Organizations.Select(organization => organization.OrganizationId).ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.All(tables.DirectoryGroups, group => Assert.Contains(group.OrganizationId, organizations));
        Assert.All(tables.DirectoryGroupMembers, member => Assert.Equal(groups[member.DirectoryGroupId].OrganizationId, employees[member.EmployeeId].OrganizationId));

        var assignments = tables.Assignments.ToDictionary(assignment => assignment.AssignmentId, StringComparer.OrdinalIgnoreCase);
        foreach (var row in tables.AssignmentScopes.Where(row => row.Kind == ScopeKind.DirectoryGroup))
        {
            Assert.Equal(assignments[row.AssignmentId].OrganizationId, groups[row.Value!].OrganizationId);
        }
    }

    private static AccessConfigurationTables Shipped() => AccessConfigurationSeed.Compose(Contributions());

    private static ServiceProvider Compose(AccessConfigurationTables tables)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddPlatformCore();
        services.AddPlatformInfrastructure(new ConfigurationBuilder().Build(), tables);

        return services.BuildServiceProvider();
    }

    private static IReadOnlyList<string> Validate(AccessConfigurationTables tables)
        => AccessConfigurationValidator.Validate(new AccessConfigurationDraft(tables));
}
