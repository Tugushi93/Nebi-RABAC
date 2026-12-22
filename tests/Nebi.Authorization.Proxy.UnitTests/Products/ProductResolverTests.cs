using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Proxy.Resolvers;
using Nebi.Authorization.Proxy.Routing;
using Nebi.Authorization.Proxy.UnitTests.TestDoubles;

namespace Nebi.Authorization.Proxy.UnitTests.Products;

public class ProductResolverTests
{
    private static readonly ProductCatalog Catalog = new(
    [
        TestData.Product("hr", AuthorizationMode.ScopedRbac),
        TestData.Product("crm", AuthorizationMode.StandardRbac),
        TestData.Product("legacy", AuthorizationMode.StandardRbac, enabled: false)
    ]);

    private readonly ProductResolver _resolver = new(Catalog);

    [Fact]
    public void Resolve_returns_the_product_named_by_route_metadata()
    {
        var context = TestData.HttpContextWithRoute(new Dictionary<string, string>
        {
            [ProductRouteMetadata.ProductId] = "hr"
        });

        var result = _resolver.Resolve(context);

        Assert.True(result.Succeeded);
        Assert.Equal("hr", result.Product!.ProductId);
        Assert.Equal(AuthorizationMode.ScopedRbac, result.Product.AuthorizationMode);
        Assert.True(result.IsProtected);
    }

    [Fact]
    public void Resolve_ignores_a_client_supplied_product_identifier()
    {
        // The header names crm; the route metadata names hr. Only the route metadata counts,
        // otherwise a caller could pick the authorization strategy applied to its own request.
        var context = TestData.HttpContextWithRoute(new Dictionary<string, string>
        {
            [ProductRouteMetadata.ProductId] = "hr"
        });
        context.Request.Headers["X-Nebi-Product-Id"] = "crm";

        var result = _resolver.Resolve(context);

        Assert.Equal("hr", result.Product!.ProductId);
    }

    [Fact]
    public void Resolve_fails_when_no_route_matched()
    {
        var result = _resolver.Resolve(TestData.HttpContextWithRoute(metadata: null));

        Assert.False(result.Succeeded);
        Assert.Equal(ReasonCodes.RouteMetadataMissing, result.ReasonCode);
    }

    [Fact]
    public void Resolve_fails_when_the_route_declares_no_product()
    {
        var context = TestData.HttpContextWithRoute(new Dictionary<string, string>
        {
            ["Something.Else"] = "hr"
        });

        var result = _resolver.Resolve(context);

        Assert.False(result.Succeeded);
        Assert.Equal(ReasonCodes.RouteMetadataMissing, result.ReasonCode);
    }

    [Fact]
    public void Resolve_fails_for_an_unknown_product()
    {
        var context = TestData.HttpContextWithRoute(new Dictionary<string, string>
        {
            [ProductRouteMetadata.ProductId] = "billing"
        });

        var result = _resolver.Resolve(context);

        Assert.False(result.Succeeded);
        Assert.Equal(ReasonCodes.ProductUnknown, result.ReasonCode);
    }

    [Fact]
    public void Resolve_fails_for_a_disabled_product()
    {
        var context = TestData.HttpContextWithRoute(new Dictionary<string, string>
        {
            [ProductRouteMetadata.ProductId] = "legacy"
        });

        var result = _resolver.Resolve(context);

        Assert.False(result.Succeeded);
        Assert.Equal(ReasonCodes.ProductDisabled, result.ReasonCode);
    }

    [Fact]
    public void Resolve_marks_a_route_public_only_on_an_explicit_false()
    {
        var context = TestData.HttpContextWithRoute(new Dictionary<string, string>
        {
            [ProductRouteMetadata.ProductId] = "crm",
            [ProductRouteMetadata.Protected] = "false"
        });

        var result = _resolver.Resolve(context);

        Assert.True(result.Succeeded);
        Assert.False(result.IsProtected);
    }

    [Theory]
    [InlineData("true")]
    [InlineData("TRUE")]
    [InlineData("yes")]
    [InlineData("")]
    [InlineData("0")]
    public void Resolve_treats_anything_but_false_as_protected(string value)
    {
        // A typo in the metadata value must not quietly open a route to anonymous traffic.
        var context = TestData.HttpContextWithRoute(new Dictionary<string, string>
        {
            [ProductRouteMetadata.ProductId] = "crm",
            [ProductRouteMetadata.Protected] = value
        });

        Assert.True(_resolver.Resolve(context).IsProtected);
    }
}
