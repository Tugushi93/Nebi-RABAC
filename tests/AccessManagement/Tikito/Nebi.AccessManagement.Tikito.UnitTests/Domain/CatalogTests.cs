using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.Tikito.Core.Domain;
using Nebi.AccessManagement.Tikito.Core.Domain.Catalog;
using Nebi.AccessManagement.Tikito.UnitTests.Fixtures;

namespace Nebi.AccessManagement.Tikito.UnitTests.Domain;

/// <summary>What Tikito declares about itself, and that the seed agrees.</summary>
public class CatalogTests
{
    [Fact]
    public void Every_declared_key_belongs_to_the_product_and_is_distinct()
    {
        Assert.NotEmpty(TikitoPermissionCatalog.All);
        Assert.All(TikitoPermissionCatalog.All, permission => Assert.StartsWith(TikitoProduct.Id + ".", permission.PermissionKey));
        Assert.Equal(TikitoPermissionCatalog.All.Count, TikitoPermissionCatalog.All.Select(permission => permission.PermissionKey).Distinct().Count());
    }

    [Fact]
    public void Every_template_names_only_keys_the_catalogue_declares()
    {
        var keys = TikitoPermissionCatalog.All.Select(permission => permission.PermissionKey).ToHashSet(StringComparer.Ordinal);

        Assert.NotEmpty(TikitoDefaultRoleTemplates.All);
        Assert.All(TikitoDefaultRoleTemplates.All, template => Assert.All(template.PermissionKeys, key => Assert.Contains(key, keys)));
        Assert.All(TikitoDefaultRoleTemplates.All, template => Assert.StartsWith("tmpl-" + TikitoProduct.Id + "-", template.TemplateRoleId));
    }

    [Fact]
    public void The_seed_carries_exactly_what_the_catalogue_declares()
    {
        var seeded = TestSeed.Default();

        foreach (var permission in TikitoPermissionCatalog.All)
        {
            var row = Assert.Single(seeded.Permissions, candidate => candidate.PermissionKey == permission.PermissionKey);
            Assert.Equal(permission.TargetDimension, row.TargetDimension);
            Assert.Equal(permission.Status, row.Status);
            Assert.Equal(TikitoProduct.Id, row.ProductId);
        }

        foreach (var template in TikitoDefaultRoleTemplates.All)
        {
            Assert.Single(seeded.RoleTemplates, candidate => candidate.TemplateRoleId == template.TemplateRoleId);
            Assert.Equal(
                template.PermissionKeys.OrderBy(key => key, StringComparer.Ordinal),
                seeded.RoleTemplatePermissions.Where(link => link.TemplateRoleId == template.TemplateRoleId).Select(link => link.PermissionKey).OrderBy(key => key, StringComparer.Ordinal));
        }
    }

    [Fact]
    public void Every_ticket_key_including_the_listing_is_declared_over_the_Brand_dimension()
    {
        // A ticket belongs to a brand, so every per-ticket key is decided over one brand, and the
        // listing shows only the tickets of the brands in reach: it carries the Brand dimension too
        // and is narrowed by scope resolution. Only the report key declares no dimension.
        Assert.Equal(ScopeDimension.Brand, TikitoPermissionCatalog.All.Single(permission => permission.PermissionKey == TikitoPermissionCatalog.TicketList).TargetDimension);
        Assert.Equal(ScopeDimension.None, TikitoPermissionCatalog.All.Single(permission => permission.PermissionKey == TikitoPermissionCatalog.ReportRead).TargetDimension);
        Assert.All(
            TikitoPermissionCatalog.All.Where(permission => permission.PermissionKey is not TikitoPermissionCatalog.ReportRead),
            permission => Assert.Equal(ScopeDimension.Brand, permission.TargetDimension));
        Assert.Equal(8, TikitoPermissionCatalog.All.Count);
    }
}
