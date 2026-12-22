using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Nebi.Authorization.Configuration;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.Proxy.Routing;
using Yarp.ReverseProxy.Configuration;
using Yarp.ReverseProxy.Forwarder;
using Yarp.ReverseProxy.Model;

namespace Nebi.Authorization.Proxy.UnitTests.TestDoubles;

/// <summary>Builders that keep the tests about the behaviour under test rather than about setup.</summary>
public static class TestData
{
    public static Product Product(
        string productId = "hr",
        AuthorizationMode mode = AuthorizationMode.ScopedRbac,
        bool enabled = true,
        string? pathPrefix = null) => new()
        {
            ProductId = productId,
            DisplayName = productId,
            AuthorizationMode = mode,
            Enabled = enabled,
            PathPrefix = pathPrefix ?? "/" + productId
        };

    public static ProductOptions ProductOptions(
        string? productId = "hr",
        string? mode = "ScopedRbac",
        bool? enabled = true,
        string? pathPrefix = "/hr") => new()
        {
            ProductId = productId,
            DisplayName = productId,
            AuthorizationMode = mode,
            Enabled = enabled,
            PathPrefix = pathPrefix
        };

    public static AuthorizationContext Context(
        string permissionKey = "hr.employee.update",
        ScopeRequirement scope = ScopeRequirement.None) => new()
        {
            UserId = "user-1",
            ProductId = "hr",
            OrganizationId = "org-1",
            PermissionKey = permissionKey,
            ScopeRequirement = scope,
            CorrelationId = "correlation-1"
        };

    public static PermissionManifestEntry Entry(
        string permissionKey = "hr.employee.update",
        ScopeRequirement scope = ScopeRequirement.None,
        ResourceTargetDescriptor? target = null,
        string method = "PUT",
        string routePattern = "/employees/{employeeId}") => new()
        {
            ProductId = "hr",
            Method = method,
            RoutePattern = routePattern,
            PermissionKey = permissionKey,
            ScopeRequirement = scope,
            ResourceTarget = target
        };

    public static ResourceTargetDescriptor RouteTarget(string key = "employeeId", string resourceType = "Person")
        => new()
        {
            ResourceType = resourceType,
            Source = ResourceTargetSource.Route,
            Key = key
        };

    public static AuthorizationRequest Request(
        PermissionManifestEntry entry,
        IReadOnlyDictionary<string, string?>? routeValues = null,
        AuthorizationContext? context = null,
        AuthorizationMode productMode = AuthorizationMode.ScopedRbac) => new()
        {
            Context = context ?? Context(entry.PermissionKey, entry.ScopeRequirement),
            Permission = entry,
            ProductAuthorizationMode = productMode,
            RouteValues = routeValues ?? new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        };

    public static IOptions<T> Options<T>(T value) where T : class => Microsoft.Extensions.Options.Options.Create(value);

    /// <summary>
    /// Builds an <see cref="HttpContext"/> whose matched endpoint carries YARP route metadata,
    /// which is how the product resolver learns which product a request belongs to.
    /// </summary>
    public static HttpContext HttpContextWithRoute(
        IReadOnlyDictionary<string, string>? metadata,
        string path = "/hr/employees/42",
        string method = "GET")
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        context.Request.Method = method;

        if (metadata is not null)
        {
            var routeConfig = new RouteConfig
            {
                RouteId = "test-route",
                ClusterId = "test-cluster",
                Match = new RouteMatch { Path = path },
                Metadata = metadata
            };

            var routeModel = new RouteModel(routeConfig, cluster: null, HttpTransformer.Default);

            context.SetEndpoint(new Endpoint(
                _ => Task.CompletedTask,
                new EndpointMetadataCollection(routeModel),
                "test-route"));
        }

        return context;
    }
}
