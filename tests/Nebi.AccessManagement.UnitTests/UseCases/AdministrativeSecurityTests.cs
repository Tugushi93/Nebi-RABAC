using Nebi.AccessManagement.Core.Application;
using Nebi.AccessManagement.Core.Application.Features.Assignments.CreateAssignment;
using Nebi.AccessManagement.Core.Application.Features.Audit.GetAuditHistory;
using Nebi.AccessManagement.Core.Application.Features.Groups.CreateGroup;
using Nebi.AccessManagement.Core.Application.Features.Groups.ListGroups;
using Nebi.AccessManagement.Core.Application.Features.Organizations.ListOrganizations;
using Nebi.AccessManagement.Core.Application.Features.Products.ListProducts;
using Nebi.AccessManagement.Core.Application.Features.Roles.ListRoles;
using Nebi.AccessManagement.Core.Application.Features.Groups.AddGroupMember;

namespace Nebi.AccessManagement.UnitTests.UseCases;

/// <summary>
/// Who may administer what.
/// </summary>
/// <remarks>
/// The Access Management API is protected by the access model it manages. An administrator holds
/// an access.* permission through an ordinary group, role and assignment. These tests check that the
/// surface is not open to any authenticated caller, and that an administrator cannot widen their
/// own access.
/// </remarks>
public class AdministrativeSecurityTests
{
    [Fact]
    public void An_authenticated_user_without_administrative_rights_cannot_read()
    {
        using var host = new AccessManagementTestHost();

        var result = host.Handler<ListGroupsHandler>().Handle(
            AccessManagementTestHost.Context("hr", "org-a", AccessManagementTestHost.NonAdministrator));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Forbidden, result.ErrorCode);
    }

    [Fact]
    public void An_authenticated_user_without_administrative_rights_cannot_write()
    {
        using var host = new AccessManagementTestHost();

        var result = host.Handler<CreateGroupHandler>().Handle(
            AccessManagementTestHost.Context("hr", "org-a", AccessManagementTestHost.NonAdministrator),
            new CreateGroupRequest("Should not exist", "grp-should-not-exist"));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Forbidden, result.ErrorCode);
        Assert.Null(host.Reader.GetCurrent().FindGroup("grp-should-not-exist"));
    }

    [Fact]
    public void A_request_with_no_actor_is_unauthenticated_rather_than_forbidden()
    {
        using var host = new AccessManagementTestHost();

        var result = host.Handler<ListGroupsHandler>().Handle(
            AccessManagementTestHost.Context("hr", "org-a", actorId: ""));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Unauthenticated, result.ErrorCode);
    }

    [Fact]
    public void An_administrator_of_one_organization_cannot_administer_another()
    {
        // Keti administers org-a. org-b is not hers, and the refusal does not depend on what she
        // is trying to do there.
        using var host = new AccessManagementTestHost();

        var read = host.Handler<ListGroupsHandler>()
            .Handle(AccessManagementTestHost.Context("hr", "org-b", AccessManagementTestHost.AccessManagerA));

        var write = host.Handler<CreateGroupHandler>().Handle(
            AccessManagementTestHost.Context("hr", "org-b", AccessManagementTestHost.AccessManagerA),
            new CreateGroupRequest("Cross organization", "grp-cross-org"));

        Assert.Equal(OperationErrorCodes.Forbidden, read.ErrorCode);
        Assert.Equal(OperationErrorCodes.Forbidden, write.ErrorCode);
        Assert.Null(host.Reader.GetCurrent().FindGroup("grp-cross-org"));
    }

    [Fact]
    public void The_administrator_of_the_other_organization_can()
    {
        using var host = new AccessManagementTestHost();

        var result = host.Handler<ListGroupsHandler>()
            .Handle(AccessManagementTestHost.Context("hr", "org-b", AccessManagementTestHost.AccessManagerB));

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void An_administrator_cannot_add_themselves_to_a_group()
    {
        // Adding yourself to a group is granting yourself whatever the group holds.
        using var host = new AccessManagementTestHost();
        var context = AccessManagementTestHost.Context("hr", "org-a");

        var result = host.Handler<AddGroupMemberHandler>()
            .Handle(context, "grp-a-hr-managers", AccessManagementTestHost.AccessManagerA);

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Forbidden, result.ErrorCode);
    }

    [Fact]
    public void An_administrator_cannot_assign_a_role_to_a_group_they_belong_to()
    {
        using var host = new AccessManagementTestHost();
        var context = AccessManagementTestHost.Context(
            AccessConfigurationSeedProductIds.Access, "org-a");

        // grp-a-access-managers is Keti's own group.
        var result = host.Handler<CreateAssignmentHandler>()
            .Handle(context, "grp-a-access-managers", new CreateAssignmentRequest("role-a-access-auditor"));

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Forbidden, result.ErrorCode);
    }

    [Fact]
    public void An_auditor_can_read_but_not_write()
    {
        // Read without write is a real distinction, not a label: the two use different keys.
        using var host = new AccessManagementTestHost();
        var context = AccessManagementTestHost.Context("hr", "org-a", "user-nino");

        // Give Nino the auditor role through a group she is not administering with. The access
        // product carries the administrative permissions and is platform-managed, so wiring this
        // up is a platform action rather than something an organization administrator can do.
        var admin = AccessManagementTestHost.Context(
            AccessConfigurationSeedProductIds.Access, "org-a", AccessManagementTestHost.PlatformAdministrator);

        Assert.True(host.Handler<CreateGroupHandler>()
            .Handle(admin, new CreateGroupRequest("Auditors", "grp-a-auditors")).Succeeded);

        Assert.True(host.Handler<CreateAssignmentHandler>()
            .Handle(admin, "grp-a-auditors", new CreateAssignmentRequest("role-a-access-auditor", "assignment-a-auditor"))
            .Succeeded);

        Assert.True(host.Handler<AddGroupMemberHandler>().Handle(admin, "grp-a-auditors", "user-nino").Succeeded);

        Assert.True(host.Handler<ListGroupsHandler>().Handle(context).Succeeded);
        Assert.True(host.Handler<GetAuditHistoryHandler>().Handle(context).Succeeded);

        var write = host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupRequest("Nope", "grp-nope"));

        Assert.False(write.Succeeded);
        Assert.Equal(OperationErrorCodes.Forbidden, write.ErrorCode);
    }

    [Fact]
    public void Organizations_are_listed_only_where_the_caller_can_administer()
    {
        using var host = new AccessManagementTestHost();

        var forKeti = host.Handler<ListOrganizationsHandler>().Handle(AccessManagementTestHost.AccessManagerA);
        var forNobody = host.Handler<ListOrganizationsHandler>().Handle(AccessManagementTestHost.NonAdministrator);

        Assert.Equal(["org-a"], forKeti.Value!.Select(organization => organization.OrganizationId));
        Assert.Empty(forNobody.Value!);
    }

    [Fact]
    public void An_unknown_product_is_reported_as_absent_rather_than_forbidden()
    {
        // Product and organization identifiers are not secret; administrative rights are. An
        // administrator who mistypes a product needs to be told, not stonewalled.
        using var host = new AccessManagementTestHost();

        var result = host.Handler<ListRolesHandler>()
            .Handle(AccessManagementTestHost.Context("nope", "org-a"));

        Assert.Equal(OperationErrorCodes.NotFound, result.ErrorCode);
    }

    [Fact]
    public void A_product_registered_but_not_routed_by_the_proxy_says_so()
    {
        // Registering a product does not make it reachable. Chat is administrable and not routed.
        using var host = new AccessManagementTestHost();

        var products = host.Handler<ListProductsHandler>()
            .Handle(AccessManagementTestHost.AccessManagerA, "org-a");

        Assert.True(products.Value!.Single(product => product.ProductId == "hr").Routable);
        Assert.False(products.Value!.Single(product => product.ProductId == "chat").Routable);
    }
}

internal static class AccessConfigurationSeedProductIds
{
    public const string Access = "access";
}
