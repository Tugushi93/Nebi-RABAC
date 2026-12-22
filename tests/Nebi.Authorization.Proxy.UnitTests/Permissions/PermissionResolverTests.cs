using Microsoft.AspNetCore.Http;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Proxy.Resolvers;
using Nebi.Authorization.Proxy.Routing;
using Nebi.Authorization.Proxy.UnitTests.TestDoubles;

namespace Nebi.Authorization.Proxy.UnitTests.Permissions;

public class PermissionResolverTests
{
    private static readonly PermissionManifest Manifest = new(
    [
        new EndpointPermissionManifest("hr", "test-1",
        [
            TestData.Entry("hr.employee.list", ScopeRequirement.None, method: "GET", routePattern: "/employees"),
            TestData.Entry("hr.employee.self", ScopeRequirement.None, method: "GET", routePattern: "/employees/me"),
            TestData.Entry("hr.employee.read", ScopeRequirement.Person, TestData.RouteTarget(), "GET", "/employees/{employeeId}"),
            TestData.Entry("hr.employee.update", ScopeRequirement.Person, TestData.RouteTarget(), "PUT", "/employees/{employeeId}"),
            TestData.Entry("hr.vacation.approve", ScopeRequirement.Person, TestData.RouteTarget(), "POST",
                "/employees/{employeeId}/vacations/{vacationId}/approve")
        ])
    ]);

    private readonly PermissionResolver _resolver = new(Manifest);

    [Fact]
    public void Resolve_matches_the_entry_for_the_method_and_path()
    {
        var result = Resolve("PUT", "/hr/employees/42");

        Assert.True(result.Succeeded);
        Assert.Equal("hr.employee.update", result.Match!.Entry.PermissionKey);
        Assert.Equal("42", result.Match.RouteValues["employeeId"]);
    }

    [Fact]
    public void Resolve_distinguishes_methods_on_the_same_path()
    {
        Assert.Equal("hr.employee.read", Resolve("GET", "/hr/employees/42").Match!.Entry.PermissionKey);
        Assert.Equal("hr.employee.update", Resolve("PUT", "/hr/employees/42").Match!.Entry.PermissionKey);
    }

    [Fact]
    public void Resolve_prefers_a_literal_segment_over_a_route_parameter()
    {
        // "/employees/me" and "/employees/{employeeId}" both match "/employees/me". The literal
        // one is the specific declaration and must win regardless of manifest ordering.
        var result = Resolve("GET", "/hr/employees/me");

        Assert.Equal("hr.employee.self", result.Match!.Entry.PermissionKey);
    }

    [Fact]
    public void Resolve_captures_every_route_value()
    {
        var result = Resolve("POST", "/hr/employees/42/vacations/7/approve");

        Assert.Equal("hr.vacation.approve", result.Match!.Entry.PermissionKey);
        Assert.Equal("42", result.Match.RouteValues["employeeId"]);
        Assert.Equal("7", result.Match.RouteValues["vacationId"]);
    }

    [Fact]
    public void Resolve_fails_when_the_manifest_does_not_describe_the_path()
    {
        var result = Resolve("GET", "/hr/payroll/42");

        Assert.False(result.Succeeded);
        Assert.Equal(ReasonCodes.PermissionMetadataMissing, result.ReasonCode);
    }

    [Fact]
    public void Resolve_fails_when_the_manifest_does_not_describe_the_method()
    {
        var result = Resolve("DELETE", "/hr/employees/42");

        Assert.False(result.Succeeded);
        Assert.Equal(ReasonCodes.PermissionMetadataMissing, result.ReasonCode);
    }

    [Fact]
    public void Resolve_fails_when_the_product_has_no_manifest()
    {
        var result = _resolver.Resolve(
            TestData.Product("crm"),
            Request("GET", "/crm/customers"));

        Assert.False(result.Succeeded);
        Assert.Equal(ReasonCodes.PermissionManifestMissing, result.ReasonCode);
    }

    [Fact]
    public void Resolve_fails_when_the_path_is_outside_the_product_prefix()
    {
        var result = _resolver.Resolve(TestData.Product("hr"), Request("GET", "/other/employees"));

        Assert.False(result.Succeeded);
        Assert.Equal(ReasonCodes.PermissionMetadataMissing, result.ReasonCode);
    }

    [Fact]
    public void Resolve_matches_the_prefix_case_insensitively()
    {
        Assert.True(Resolve("GET", "/HR/employees").Succeeded);
    }

    private PermissionResolutionResult Resolve(string method, string path)
        => _resolver.Resolve(TestData.Product("hr"), Request(method, path));

    private static HttpContext Request(string method, string path)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        return context;
    }
}
