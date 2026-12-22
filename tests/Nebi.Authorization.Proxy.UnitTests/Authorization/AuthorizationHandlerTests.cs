using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.Proxy.Routing;
using Nebi.Authorization.Proxy.UnitTests.TestDoubles;

namespace Nebi.Authorization.Proxy.UnitTests.Authorization;

/// <summary>
/// The single handler. Both authorization models reach it; what differs is whether the matched
/// permission declares a scope requirement.
/// </summary>
public class AuthorizationHandlerTests
{
    // ---- non-scoped permissions ---------------------------------------------------------------

    [Fact]
    public async Task A_permission_with_no_scope_is_decided_without_a_resource()
    {
        var client = new RecordingAuthorizationServiceClient();
        var handler = new AuthorizationHandler(client);

        var decision = await handler.AuthorizeAsync(
            TestData.Request(TestData.Entry("crm.customer.update"), productMode: AuthorizationMode.StandardRbac),
            CancellationToken.None);

        Assert.True(decision.IsAllowed);
        Assert.Equal("crm.customer.update", client.LastContext!.PermissionKey);
        Assert.Equal(ScopeRequirement.None, client.LastContext.ScopeRequirement);
        Assert.Null(client.LastContext.ResourceType);
        Assert.Null(client.LastContext.ResourceId);
    }

    [Fact]
    public async Task A_ScopedRbac_product_may_contain_a_non_scoped_permission()
    {
        var client = new RecordingAuthorizationServiceClient();
        var handler = new AuthorizationHandler(client);

        var decision = await handler.AuthorizeAsync(
            TestData.Request(TestData.Entry("hr.employee.list"), productMode: AuthorizationMode.ScopedRbac),
            CancellationToken.None);

        Assert.True(decision.IsAllowed);
        Assert.Equal(ScopeRequirement.None, client.LastContext!.ScopeRequirement);
        Assert.Null(client.LastContext.ResourceId);
    }

    [Fact]
    public async Task The_user_organization_and_correlation_identifiers_are_carried_through()
    {
        var client = new RecordingAuthorizationServiceClient();
        var handler = new AuthorizationHandler(client);

        await handler.AuthorizeAsync(
            TestData.Request(TestData.Entry("crm.customer.list"), productMode: AuthorizationMode.StandardRbac),
            CancellationToken.None);

        Assert.Equal("user-1", client.LastContext!.UserId);
        Assert.Equal("org-1", client.LastContext.OrganizationId);
        Assert.Equal("hr", client.LastContext.ProductId);
        Assert.Equal("correlation-1", client.LastContext.CorrelationId);
    }

    // ---- scoped permissions -------------------------------------------------------------------

    [Fact]
    public async Task A_scope_bearing_permission_carries_the_resource_from_the_route()
    {
        var client = new RecordingAuthorizationServiceClient();
        var handler = new AuthorizationHandler(client);

        var entry = TestData.Entry("hr.employee.update", ScopeRequirement.Person, TestData.RouteTarget());

        var decision = await handler.AuthorizeAsync(
            TestData.Request(entry, new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["employeeId"] = "emp-1001"
            }),
            CancellationToken.None);

        Assert.True(decision.IsAllowed);
        Assert.Equal(ScopeRequirement.Person, client.LastContext!.ScopeRequirement);
        Assert.Equal("Person", client.LastContext.ResourceType);
        Assert.Equal("emp-1001", client.LastContext.ResourceId);
    }

    [Fact]
    public async Task A_Brand_scope_is_carried_the_same_way_as_a_Person_scope()
    {
        // The handler names no dimension. Whatever the manifest declares is passed along.
        var client = new RecordingAuthorizationServiceClient();
        var handler = new AuthorizationHandler(client);

        var entry = TestData.Entry(
            "hr.brand-report.read",
            ScopeRequirement.Brand,
            TestData.RouteTarget("brandId", "Brand"),
            routePattern: "/brand-reports/{brandId}");

        await handler.AuthorizeAsync(
            TestData.Request(entry, new Dictionary<string, string?> { ["brandId"] = "brand-a-1" }),
            CancellationToken.None);

        Assert.Equal(ScopeRequirement.Brand, client.LastContext!.ScopeRequirement);
        Assert.Equal("Brand", client.LastContext.ResourceType);
        Assert.Equal("brand-a-1", client.LastContext.ResourceId);
    }

    [Fact]
    public async Task A_required_resource_identifier_that_is_missing_never_reaches_a_decision()
    {
        var client = new RecordingAuthorizationServiceClient();
        var handler = new AuthorizationHandler(client);

        var entry = TestData.Entry("hr.employee.update", ScopeRequirement.Person, TestData.RouteTarget());

        var decision = await handler.AuthorizeAsync(TestData.Request(entry), CancellationToken.None);

        Assert.Equal(AuthorizationOutcome.Denied, decision.Outcome);
        Assert.Equal(ReasonCodes.ResourceTargetMissing, decision.ReasonCode);
        Assert.Equal(0, client.CallCount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_blank_resource_identifier_never_reaches_a_decision(string value)
    {
        var client = new RecordingAuthorizationServiceClient();
        var handler = new AuthorizationHandler(client);

        var entry = TestData.Entry("hr.employee.update", ScopeRequirement.Person, TestData.RouteTarget());

        var decision = await handler.AuthorizeAsync(
            TestData.Request(entry, new Dictionary<string, string?> { ["employeeId"] = value }),
            CancellationToken.None);

        Assert.Equal(ReasonCodes.ResourceTargetMissing, decision.ReasonCode);
        Assert.Equal(0, client.CallCount);
    }

    [Fact]
    public async Task A_scope_requirement_with_no_resource_target_configured_is_denied()
    {
        var client = new RecordingAuthorizationServiceClient();
        var handler = new AuthorizationHandler(client);

        var entry = TestData.Entry("hr.employee.update", ScopeRequirement.Person);

        var decision = await handler.AuthorizeAsync(TestData.Request(entry), CancellationToken.None);

        Assert.Equal(ReasonCodes.ResourceTargetNotConfigured, decision.ReasonCode);
        Assert.Equal(0, client.CallCount);
    }

    [Fact]
    public async Task A_resource_target_source_the_proxy_cannot_resolve_is_denied()
    {
        var client = new RecordingAuthorizationServiceClient();
        var handler = new AuthorizationHandler(client);

        var entry = TestData.Entry(
            "hr.employee.update",
            ScopeRequirement.Person,
            new ResourceTargetDescriptor
            {
                ResourceType = "Person",
                Source = ResourceTargetSource.Unspecified,
                Key = "employeeId"
            });

        var decision = await handler.AuthorizeAsync(
            TestData.Request(entry, new Dictionary<string, string?> { ["employeeId"] = "emp-1001" }),
            CancellationToken.None);

        Assert.Equal(ReasonCodes.ResourceTargetSourceUnsupported, decision.ReasonCode);
        Assert.Equal(0, client.CallCount);
    }

    // ---- product mode as a capability declaration ----------------------------------------------

    [Fact]
    public async Task A_scope_bearing_permission_on_a_StandardRbac_product_is_denied()
    {
        // Startup validation rejects this pairing, so reaching it means configuration changed
        // under a running process. Dropping the scope check would grant more than the manifest
        // asked for, so the request is refused instead.
        var client = new RecordingAuthorizationServiceClient();
        var handler = new AuthorizationHandler(client);

        var entry = TestData.Entry("crm.customer.update", ScopeRequirement.Person, TestData.RouteTarget("customerId"));

        var decision = await handler.AuthorizeAsync(
            TestData.Request(
                entry,
                new Dictionary<string, string?> { ["customerId"] = "cust-1" },
                productMode: AuthorizationMode.StandardRbac),
            CancellationToken.None);

        Assert.Equal(AuthorizationOutcome.Denied, decision.Outcome);
        Assert.Equal(ReasonCodes.ScopeRequirementNotSupported, decision.ReasonCode);
        Assert.Equal(0, client.CallCount);
    }

    [Fact]
    public async Task The_product_mode_does_not_decide_whether_a_scope_is_evaluated()
    {
        // A StandardRbac product with a non-scoped permission and a ScopedRbac product with the
        // same permission produce the same request. The permission decides, not the product.
        var standardClient = new RecordingAuthorizationServiceClient();
        var scopedClient = new RecordingAuthorizationServiceClient();

        var entry = TestData.Entry("crm.customer.list");

        await new AuthorizationHandler(standardClient).AuthorizeAsync(
            TestData.Request(entry, productMode: AuthorizationMode.StandardRbac), CancellationToken.None);

        await new AuthorizationHandler(scopedClient).AuthorizeAsync(
            TestData.Request(entry, productMode: AuthorizationMode.ScopedRbac), CancellationToken.None);

        Assert.Equal(scopedClient.LastContext!.ScopeRequirement, standardClient.LastContext!.ScopeRequirement);
        Assert.Equal(scopedClient.LastContext.ResourceId, standardClient.LastContext.ResourceId);
    }

    // ---- required context ----------------------------------------------------------------------

    [Theory]
    [InlineData("", ReasonCodes.Unauthenticated)]
    [InlineData("   ", ReasonCodes.Unauthenticated)]
    public async Task A_missing_user_never_reaches_a_decision(string userId, string expectedReason)
    {
        var client = new RecordingAuthorizationServiceClient();
        var handler = new AuthorizationHandler(client);

        var context = TestData.Context() with { UserId = userId };

        var decision = await handler.AuthorizeAsync(
            TestData.Request(TestData.Entry("hr.employee.list"), context: context),
            CancellationToken.None);

        Assert.Equal(expectedReason, decision.ReasonCode);
        Assert.Equal(0, client.CallCount);
    }

    [Fact]
    public async Task A_missing_organization_never_reaches_a_decision()
    {
        var client = new RecordingAuthorizationServiceClient();
        var handler = new AuthorizationHandler(client);

        var context = TestData.Context() with { OrganizationId = "" };

        var decision = await handler.AuthorizeAsync(
            TestData.Request(TestData.Entry("hr.employee.list"), context: context),
            CancellationToken.None);

        Assert.Equal(ReasonCodes.OrganizationRequired, decision.ReasonCode);
        Assert.Equal(0, client.CallCount);
    }

    [Fact]
    public async Task A_missing_product_never_reaches_a_decision()
    {
        var client = new RecordingAuthorizationServiceClient();
        var handler = new AuthorizationHandler(client);

        var context = TestData.Context() with { ProductId = "" };

        var decision = await handler.AuthorizeAsync(
            TestData.Request(TestData.Entry("hr.employee.list"), context: context),
            CancellationToken.None);

        Assert.Equal(ReasonCodes.RouteMetadataMissing, decision.ReasonCode);
        Assert.Equal(0, client.CallCount);
    }

    // ---- the decision comes from the service ---------------------------------------------------

    [Fact]
    public async Task The_denial_the_Authorization_Service_decided_is_returned_unchanged()
    {
        var client = new RecordingAuthorizationServiceClient(
            context => AuthorizationDecision.Deny(context.CorrelationId, ReasonCodes.TargetOutsideScope));

        var entry = TestData.Entry("hr.employee.update", ScopeRequirement.Person, TestData.RouteTarget());

        var decision = await new AuthorizationHandler(client).AuthorizeAsync(
            TestData.Request(entry, new Dictionary<string, string?> { ["employeeId"] = "emp-1002" }),
            CancellationToken.None);

        Assert.Equal(AuthorizationOutcome.Denied, decision.Outcome);
        Assert.Equal(ReasonCodes.TargetOutsideScope, decision.ReasonCode);
    }

    [Fact]
    public async Task An_unavailable_Authorization_Service_is_returned_unchanged()
    {
        var client = new RecordingAuthorizationServiceClient(
            context => AuthorizationDecision.Unavailable(context.CorrelationId, ReasonCodes.AuthorizationServiceTimeout));

        var decision = await new AuthorizationHandler(client).AuthorizeAsync(
            TestData.Request(TestData.Entry("hr.employee.list")),
            CancellationToken.None);

        Assert.Equal(AuthorizationOutcome.Unavailable, decision.Outcome);
        Assert.False(decision.IsAllowed);
    }

    [Fact]
    public async Task The_handler_carries_no_product_specific_knowledge()
    {
        // Any product configured with ScopedRbac uses this handler unchanged. Nothing in it names
        // a product, so onboarding one is configuration rather than code.
        var client = new RecordingAuthorizationServiceClient();

        var entry = new PermissionManifestEntry
        {
            ProductId = "finance",
            Method = "PUT",
            RoutePattern = "/ledgers/{ledgerId}",
            PermissionKey = "finance.ledger.update",
            ScopeRequirement = ScopeRequirement.Brand,
            ResourceTarget = new ResourceTargetDescriptor
            {
                ResourceType = "Brand",
                Source = ResourceTargetSource.Route,
                Key = "ledgerId"
            }
        };

        var decision = await new AuthorizationHandler(client).AuthorizeAsync(
            TestData.Request(entry, new Dictionary<string, string?> { ["ledgerId"] = "brand-a-1" }),
            CancellationToken.None);

        Assert.True(decision.IsAllowed);
        Assert.Equal("Brand", client.LastContext!.ResourceType);
        Assert.Equal("brand-a-1", client.LastContext.ResourceId);
    }
}
