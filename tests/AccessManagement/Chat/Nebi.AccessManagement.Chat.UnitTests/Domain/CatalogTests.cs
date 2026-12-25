using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.Chat.Core.Domain;
using Nebi.AccessManagement.Chat.Core.Domain.Catalog;
using Nebi.AccessManagement.Chat.UnitTests.Fixtures;

namespace Nebi.AccessManagement.Chat.UnitTests.Domain;

/// <summary>What Chat declares about itself, and that the seed agrees.</summary>
public class CatalogTests
{
    [Fact]
    public void Every_declared_key_belongs_to_the_product_and_is_distinct()
    {
        Assert.NotEmpty(ChatPermissionCatalog.All);
        Assert.All(ChatPermissionCatalog.All, permission => Assert.StartsWith(ChatProduct.Id + ".", permission.PermissionKey));
        Assert.Equal(ChatPermissionCatalog.All.Count, ChatPermissionCatalog.All.Select(permission => permission.PermissionKey).Distinct().Count());
    }

    [Fact]
    public void Every_template_names_only_keys_the_catalogue_declares()
    {
        var keys = ChatPermissionCatalog.All.Select(permission => permission.PermissionKey).ToHashSet(StringComparer.Ordinal);

        Assert.NotEmpty(ChatDefaultRoleTemplates.All);
        Assert.All(ChatDefaultRoleTemplates.All, template => Assert.All(template.PermissionKeys, key => Assert.Contains(key, keys)));
        Assert.All(ChatDefaultRoleTemplates.All, template => Assert.StartsWith("tmpl-" + ChatProduct.Id + "-", template.TemplateRoleId));
    }

    [Fact]
    public void The_seed_carries_exactly_what_the_catalogue_declares()
    {
        var seeded = TestSeed.Default();

        foreach (var permission in ChatPermissionCatalog.All)
        {
            var row = Assert.Single(seeded.Permissions, candidate => candidate.PermissionKey == permission.PermissionKey);
            Assert.Equal(permission.TargetDimension, row.TargetDimension);
            Assert.Equal(permission.Status, row.Status);
            Assert.Equal(ChatProduct.Id, row.ProductId);
        }

        foreach (var template in ChatDefaultRoleTemplates.All)
        {
            Assert.Single(seeded.RoleTemplates, candidate => candidate.TemplateRoleId == template.TemplateRoleId);
            Assert.Equal(
                template.PermissionKeys.OrderBy(key => key, StringComparer.Ordinal),
                seeded.RoleTemplatePermissions.Where(link => link.TemplateRoleId == template.TemplateRoleId).Select(link => link.PermissionKey).OrderBy(key => key, StringComparer.Ordinal));
        }
    }

    [Fact]
    public void A_Standard_RBAC_product_declares_no_scope_bearing_key()
    {
        Assert.All(ChatPermissionCatalog.All, permission => Assert.Equal(ScopeDimension.None, permission.TargetDimension));
    }
}
