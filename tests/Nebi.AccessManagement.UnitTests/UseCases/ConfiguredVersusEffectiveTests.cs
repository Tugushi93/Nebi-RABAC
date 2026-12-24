using Nebi.AccessManagement.Core.Application.Features.Users.GetUserAccess;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.PublicContracts;
using Nebi.AccessManagement.Infrastructure.Seed;

namespace Nebi.AccessManagement.UnitTests.UseCases;

/// <summary>
/// The configured and effective distinction, at the two gates the HTTP API cannot reach.
/// </summary>
/// <remarks>
/// A product's own global status has no write endpoint — it is platform catalog configuration —
/// so the only way to exercise it is to compose a host over tables that declare it. Everything
/// else about the distinction is covered over real HTTP in
/// <c>AN.ConfiguredVsEffectivePermissions.feature</c>.
/// </remarks>
public class ConfiguredVersusEffectiveTests
{
    [Fact]
    public void A_globally_disabled_product_leaves_the_configuration_and_removes_the_effectiveness()
    {
        using var host = new AccessManagementTestHost(WithCrmRetiredGlobally());

        // Read as the platform tier. An organization administrator cannot administer a product
        // that is globally off, and that guard is not weakened to make this readable.
        var result = host.Handler<GetUserAccessHandler>()
            .Handle(AccessManagementTestHost.Context("crm", "org-a", AccessManagementTestHost.PlatformAdministrator), "user-dato");

        Assert.True(result.Succeeded);

        Assert.Equal("Disabled", result.Value!.ProductStatus);
        Assert.Equal("product_inactive", result.Value.Reason);

        // Retiring a product deletes nobody's configuration.
        Assert.Contains("crm.customer.update", result.Value.ConfiguredPermissions);
        Assert.Equal(2, result.Value.Assignments.Count);

        // And none of it is usable.
        Assert.Empty(result.Value.EffectivePermissions);
        Assert.All(
            result.Value.IneffectivePermissions,
            permission => Assert.Equal("product_inactive", permission.Reason));
    }

    [Fact]
    public void A_key_the_catalog_has_retired_is_configured_and_not_effective()
    {
        // A role may still carry a key the catalog no longer offers. The engine refuses it as
        // unknown; the summary must say the same rather than listing it as usable.
        using var host = new AccessManagementTestHost(WithCrmReadRetired());

        var result = host.Handler<GetUserAccessHandler>()
            .Handle(AccessManagementTestHost.Context("crm", "org-a"), "user-dato");

        Assert.True(result.Succeeded);
        Assert.Equal("allowed", result.Value!.Reason);

        Assert.Contains("crm.customer.read", result.Value.ConfiguredPermissions);
        Assert.DoesNotContain("crm.customer.read", result.Value.EffectivePermissions);

        Assert.Contains(
            result.Value.IneffectivePermissions,
            permission => permission.PermissionKey == "crm.customer.read"
                && permission.Reason == "unknown_permission");

        // The keys the catalog still offers are unaffected.
        Assert.Contains("crm.customer.update", result.Value.EffectivePermissions);
    }

    [Fact]
    public void Effective_is_always_a_subset_of_configured()
    {
        using var host = new AccessManagementTestHost();

        foreach (var (product, user) in new[] { ("crm", "user-dato"), ("hr", "user-nino"), ("hr", "user-zura") })
        {
            var result = host.Handler<GetUserAccessHandler>()
                .Handle(AccessManagementTestHost.Context(product, "org-a"), user);

            Assert.True(result.Succeeded);

            Assert.Empty(result.Value!.EffectivePermissions.Except(
                result.Value.ConfiguredPermissions, StringComparer.OrdinalIgnoreCase));

            // The ineffective list is exactly the difference, never an approximation of it.
            Assert.Equal(
                result.Value.ConfiguredPermissions
                    .Except(result.Value.EffectivePermissions, StringComparer.OrdinalIgnoreCase)
                    .OrderBy(key => key, StringComparer.Ordinal),
                result.Value.IneffectivePermissions
                    .Select(permission => permission.PermissionKey)
                    .OrderBy(key => key, StringComparer.Ordinal));
        }
    }

    [Fact]
    public void Both_lists_are_distinct_and_ordered()
    {
        using var host = new AccessManagementTestHost();

        var result = host.Handler<GetUserAccessHandler>()
            .Handle(AccessManagementTestHost.Context("crm", "org-a"), "user-dato");

        // user-dato holds crm.customer.read through two assignments. It is named once.
        Assert.Equal(
            result.Value!.ConfiguredPermissions.Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            result.Value.ConfiguredPermissions.Count);

        Assert.Equal(
            result.Value.ConfiguredPermissions.OrderBy(key => key, StringComparer.Ordinal),
            result.Value.ConfiguredPermissions);

        Assert.Equal(
            result.Value.EffectivePermissions.OrderBy(key => key, StringComparer.Ordinal),
            result.Value.EffectivePermissions);

        Assert.Equal(
            result.Value.Assignments.Select(assignment => assignment.AssignmentId)
                .OrderBy(id => id, StringComparer.Ordinal),
            result.Value.Assignments.Select(assignment => assignment.AssignmentId));
    }

    private static AccessConfigurationTables WithCrmRetiredGlobally()
    {
        var tables = AccessConfigurationSeed.Create();

        return tables with
        {
            Products =
            [
                .. tables.Products.Select(product => product.ProductId == "crm"
                    ? product with { Status = EntityStatus.Disabled }
                    : product)
            ]
        };
    }

    private static AccessConfigurationTables WithCrmReadRetired()
    {
        var tables = AccessConfigurationSeed.Create();

        return tables with
        {
            Permissions =
            [
                .. tables.Permissions.Select(permission => permission.PermissionKey == "crm.customer.read"
                    ? permission with { Status = EntityStatus.Disabled }
                    : permission)
            ]
        };
    }
}
