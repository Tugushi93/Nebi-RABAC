using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.HR.Core.Domain;
using Nebi.AccessManagement.HR.Core.Domain.Catalog;
using Nebi.AccessManagement.HR.UnitTests.Fixtures;

namespace Nebi.AccessManagement.HR.UnitTests.Domain;

/// <summary>What HR declares about itself, and that the seed agrees.</summary>
public class CatalogTests
{
    [Fact]
    public void Every_declared_key_belongs_to_the_product_and_is_distinct()
    {
        Assert.NotEmpty(HrPermissionCatalog.All);
        Assert.All(HrPermissionCatalog.All, permission => Assert.StartsWith(HrProduct.Id + ".", permission.PermissionKey));
        Assert.Equal(HrPermissionCatalog.All.Count, HrPermissionCatalog.All.Select(permission => permission.PermissionKey).Distinct().Count());
    }

    [Fact]
    public void Every_template_names_only_keys_the_catalogue_declares()
    {
        var keys = HrPermissionCatalog.All.Select(permission => permission.PermissionKey).ToHashSet(StringComparer.Ordinal);

        Assert.NotEmpty(HrDefaultRoleTemplates.All);
        Assert.All(HrDefaultRoleTemplates.All, template => Assert.All(template.PermissionKeys, key => Assert.Contains(key, keys)));
        Assert.All(HrDefaultRoleTemplates.All, template => Assert.StartsWith("tmpl-" + HrProduct.Id + "-", template.TemplateRoleId));
    }

    [Fact]
    public void The_seed_carries_exactly_what_the_catalogue_declares()
    {
        var seeded = TestSeed.Default();

        foreach (var permission in HrPermissionCatalog.All)
        {
            var row = Assert.Single(seeded.Permissions, candidate => candidate.PermissionKey == permission.PermissionKey);
            Assert.Equal(permission.TargetDimension, row.TargetDimension);
            Assert.Equal(permission.Status, row.Status);
            Assert.Equal(HrProduct.Id, row.ProductId);
        }

        foreach (var template in HrDefaultRoleTemplates.All)
        {
            Assert.Single(seeded.RoleTemplates, candidate => candidate.TemplateRoleId == template.TemplateRoleId);
            Assert.Equal(
                template.PermissionKeys.OrderBy(key => key, StringComparer.Ordinal),
                seeded.RoleTemplatePermissions.Where(link => link.TemplateRoleId == template.TemplateRoleId).Select(link => link.PermissionKey).OrderBy(key => key, StringComparer.Ordinal));
        }
    }

    [Fact]
    public void Scoped_keys_are_declared_with_the_dimension_the_engine_evaluates_them_over()
    {
        Assert.Equal(ScopeDimension.Person, HrPermissionCatalog.All.Single(permission => permission.PermissionKey == HrPermissionCatalog.EmployeeUpdate).TargetDimension);
        Assert.Equal(ScopeDimension.Brand, HrPermissionCatalog.All.Single(permission => permission.PermissionKey == HrPermissionCatalog.BrandReportRead).TargetDimension);
        // Listing employees is a collection permission over people: a listing shows only the
        // employees inside the caller's reach, so the key carries the Person dimension and is
        // narrowed by scope resolution rather than decided over one target.
        Assert.Equal(ScopeDimension.Person, HrPermissionCatalog.All.Single(permission => permission.PermissionKey == HrPermissionCatalog.EmployeeList).TargetDimension);
        Assert.Equal(ScopeDimension.None, HrPermissionCatalog.All.Single(permission => permission.PermissionKey == HrPermissionCatalog.ProfileRead).TargetDimension);
    }
}
