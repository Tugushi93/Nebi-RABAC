using EntityStatus = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.Platform.Core.Application.Features.Context.GetAccessManagementContext;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationAdministrators.RevokeOrganizationAdministrator;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationProducts.DisableOrganizationProduct;
using Nebi.AccessManagement.Platform.UnitTests.Fixtures;

namespace Nebi.AccessManagement.Platform.UnitTests.Application.Features.Context;

/// <summary>
/// The one read an administrative client makes before it can render anything.
/// </summary>
/// <remarks>
/// The product is never in the token and never chosen by the server. A client switches product by
/// reading the products of the resolved organization and calling that product's routes; nothing
/// here is a session, and nothing here is permission to act.
/// </remarks>
public class AccessManagementContextTests
{
    private static AccessManagementContextQuery Query(string actor, string? organization = null, params string[] asserted)
        => new(actor, asserted, organization, "corr");

    [Fact]
    public void An_organization_administrator_with_one_membership_gets_that_organization_without_selecting_it()
    {
        using var host = new PlatformTestHost();

        var context = host.Handler<GetAccessManagementContextHandler>().Handle(Query(PlatformTestHost.AccessManagerA, null, "org-a")).Value!;

        Assert.Equal(PlatformTestHost.AccessManagerA, context.User.UserId);
        Assert.Equal("org-a", context.Organization!.OrganizationId);
        Assert.True(context.Administration.IsOrganizationAdmin);
        Assert.False(context.Administration.IsPlatformAdmin);
        Assert.Null(context.PlatformCapabilities);
    }

    [Fact]
    public void The_enabled_business_products_are_listed_with_their_capabilities_and_the_access_product_is_not()
    {
        using var host = new PlatformTestHost();

        var context = host.Handler<GetAccessManagementContextHandler>().Handle(Query(PlatformTestHost.AccessManagerA, "org-a", "org-a")).Value!;

        Assert.Equal([TestProducts.Scoped, TestProducts.Standard], context.Products.Select(product => product.ProductId));

        var alpha = context.Products.Single(product => product.ProductId == TestProducts.Scoped);
        Assert.True(alpha.SupportsScopes);
        Assert.Equal(6, alpha.SupportedScopeKinds.Count);
        Assert.True(alpha.Capabilities.CanManageScopes);
        Assert.True(alpha.Capabilities.CanManageGroups);

        var beta = context.Products.Single(product => product.ProductId == TestProducts.Standard);
        Assert.False(beta.SupportsScopes);
        Assert.Empty(beta.SupportedScopeKinds);
        Assert.False(beta.Capabilities.CanManageScopes);
        Assert.True(beta.Capabilities.CanViewAudit);
    }

    [Fact]
    public void The_same_identity_reads_two_organizations_by_selecting_each_without_a_new_token()
    {
        // Giorgi belongs to org-a and org-b. The token asserts both; the organization is chosen
        // per request, which is the whole of product and organization switching.
        using var host = new PlatformTestHost(TestSeed.With(tables => tables with
        {
            GroupMemberships = [.. tables.GroupMemberships, new Nebi.AccessManagement.MockData.Domain.Entities.GroupMembership("mem-giorgi-b", "grp-b-access-managers")]
        }));

        var ambiguous = host.Handler<GetAccessManagementContextHandler>().Handle(Query("user-giorgi", null, "org-a", "org-b"));
        Assert.Equal(OperationErrorCodes.ValidationFailed, ambiguous.ErrorCode);

        var orgB = host.Handler<GetAccessManagementContextHandler>().Handle(Query("user-giorgi", "org-b", "org-a", "org-b")).Value!;
        Assert.Equal("org-b", orgB.Organization!.OrganizationId);
        Assert.Equal([TestProducts.Standard], orgB.Products.Select(product => product.ProductId));

        // In org-a Giorgi is a member but not an administrator: nothing to administer there.
        var orgA = host.Handler<GetAccessManagementContextHandler>().Handle(Query("user-giorgi", "org-a", "org-a", "org-b"));
        Assert.Equal(OperationErrorCodes.Forbidden, orgA.ErrorCode);
    }

    [Fact]
    public void A_selected_organization_must_be_asserted_by_the_token_and_still_true_in_the_configuration()
    {
        using var host = new PlatformTestHost();

        var notAsserted = host.Handler<GetAccessManagementContextHandler>().Handle(Query(PlatformTestHost.AccessManagerA, "org-a"));
        var notAMember = host.Handler<GetAccessManagementContextHandler>().Handle(Query(PlatformTestHost.AccessManagerA, "org-b", "org-a", "org-b"));
        var unknown = host.Handler<GetAccessManagementContextHandler>().Handle(Query(PlatformTestHost.AccessManagerA, "org-nope", "org-nope"));

        Assert.Equal(OperationErrorCodes.Forbidden, notAsserted.ErrorCode);
        Assert.Equal(OperationErrorCodes.Forbidden, notAMember.ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, unknown.ErrorCode);
    }

    [Fact]
    public void A_non_administrator_a_disabled_account_and_no_actor_are_refused()
    {
        using var host = new PlatformTestHost(TestSeed.With(tables => tables with
        {
            Users = [.. tables.Users.Select(user => user.UserId == PlatformTestHost.AccessManagerB ? user with { Status = EntityStatus.Disabled } : user)]
        }));

        Assert.Equal(OperationErrorCodes.Forbidden, host.Handler<GetAccessManagementContextHandler>().Handle(Query(PlatformTestHost.NonAdministrator, null, "org-a")).ErrorCode);
        Assert.Equal(OperationErrorCodes.Forbidden, host.Handler<GetAccessManagementContextHandler>().Handle(Query(PlatformTestHost.AccessManagerB, "org-b", "org-b")).ErrorCode);
        Assert.Equal(OperationErrorCodes.Unauthenticated, host.Handler<GetAccessManagementContextHandler>().Handle(Query("", null)).ErrorCode);
    }

    [Fact]
    public void A_platform_administrator_gets_the_platform_half_and_may_select_any_organization()
    {
        using var host = new PlatformTestHost();

        var unselected = host.Handler<GetAccessManagementContextHandler>().Handle(Query(PlatformTestHost.PlatformAdministrator)).Value!;
        Assert.True(unselected.Administration.IsPlatformAdmin);
        Assert.Null(unselected.Organization);
        Assert.Empty(unselected.Products);
        Assert.True(unselected.PlatformCapabilities!.CanManageOrganizations);

        var orgC = host.Handler<GetAccessManagementContextHandler>().Handle(Query(PlatformTestHost.PlatformAdministrator, "org-c")).Value!;
        Assert.Equal("org-c", orgC.Organization!.OrganizationId);
        Assert.Equal("Disabled", orgC.Organization.Status);
        Assert.True(orgC.Products.All(product => product.Capabilities.CanManageGroups));
    }

    [Fact]
    public void Product_deactivation_disappears_from_the_context_on_the_next_read()
    {
        using var host = new PlatformTestHost();
        var query = Query(PlatformTestHost.AccessManagerA, "org-a", "org-a");

        Assert.Contains(host.Handler<GetAccessManagementContextHandler>().Handle(query).Value!.Products, product => product.ProductId == TestProducts.Standard);

        Assert.True(host.Handler<DisableOrganizationProductHandler>().Handle(PlatformTestHost.PlatformAdministrator, "org-a", TestProducts.Standard, null).Succeeded);

        Assert.DoesNotContain(host.Handler<GetAccessManagementContextHandler>().Handle(query).Value!.Products, product => product.ProductId == TestProducts.Standard);
    }

    [Fact]
    public void Administrative_revocation_is_reflected_on_the_next_read()
    {
        using var host = new PlatformTestHost();
        var query = Query(PlatformTestHost.AccessManagerA, "org-a", "org-a");

        Assert.True(host.Handler<GetAccessManagementContextHandler>().Handle(query).Succeeded);

        Assert.True(host.Handler<RevokeOrganizationAdministratorHandler>().Handle(PlatformTestHost.PlatformAdministrator, "org-a", PlatformTestHost.AccessManagerA, null).Succeeded);

        Assert.Equal(OperationErrorCodes.Forbidden, host.Handler<GetAccessManagementContextHandler>().Handle(query).ErrorCode);
    }

    [Fact]
    public void Capabilities_are_exactly_the_keys_the_administrator_holds()
    {
        // The auditor template carries directory.read and audit.read only.
        using var host = new PlatformTestHost(TestSeed.With(tables => tables with
        {
            Groups = [.. tables.Groups, new Nebi.AccessManagement.MockData.Domain.Entities.Group("grp-a-auditors", "Auditors", "access", "org-a")],
            Assignments = [.. tables.Assignments, new Nebi.AccessManagement.MockData.Domain.Entities.Assignment("assignment-a-auditor", "org-a", "grp-a-auditors", "role-a-access-auditor")],
            GroupMemberships = [.. tables.GroupMemberships, new Nebi.AccessManagement.MockData.Domain.Entities.GroupMembership("mem-bidzina-a", "grp-a-auditors")]
        }));

        var context = host.Handler<GetAccessManagementContextHandler>().Handle(Query("user-bidzina", "org-a", "org-a")).Value!;

        Assert.True(context.Administration.IsOrganizationAdmin);
        Assert.All(context.Products, product =>
        {
            Assert.True(product.Capabilities.CanViewDirectory);
            Assert.True(product.Capabilities.CanViewAudit);
            Assert.False(product.Capabilities.CanManageGroups);
            Assert.False(product.Capabilities.CanManageRoles);
            Assert.False(product.Capabilities.CanManagePermissions);
            Assert.False(product.Capabilities.CanManageAssignments);
            Assert.False(product.Capabilities.CanManageScopes);
        });
    }
}
