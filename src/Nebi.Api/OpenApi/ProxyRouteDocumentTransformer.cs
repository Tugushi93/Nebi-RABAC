using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Nebi.Authorization.Configuration;
using Nebi.Authorization.Proxy.Routing;
using Yarp.ReverseProxy.Configuration;

namespace Nebi.Api.OpenApi;

/// <summary>
/// Adds the protected product routes to the application's OpenAPI document.
/// </summary>
/// <remarks>
/// <para>
/// YARP routes are configuration, not endpoints with metadata, so nothing about them is
/// discovered by document generation. Hand-writing them would drift from the configuration the
/// first time a route changed. This derives them from the two things that already define what is
/// reachable: the product catalog, which says where each product is mounted, and the endpoint
/// permission manifests, which say which method and path of that product is protected and by
/// which key.
/// </para>
/// <para>
/// The result cannot describe a route the proxy would refuse to serve, or miss one it would.
/// Requests issued from the UI go through the whole pipeline: authentication, product and
/// organization resolution, permission resolution, the decision, and only then the forwarder.
/// </para>
/// </remarks>
internal sealed class ProxyRouteDocumentTransformer : IOpenApiDocumentTransformer
{
    /// <summary>A seeded organization, so the header arrives in the UI with a value that works.</summary>
    private const string ExampleOrganization = "org-a";

    private readonly ProductCatalog _catalog;
    private readonly PermissionManifest _manifest;
    private readonly IProxyConfigProvider _proxyConfig;
    private readonly ForwardingOptions _forwarding;

    public ProxyRouteDocumentTransformer(
        ProductCatalog catalog,
        PermissionManifest manifest,
        IProxyConfigProvider proxyConfig,
        IOptions<ForwardingOptions> forwarding)
    {
        _catalog = catalog;
        _manifest = manifest;
        _proxyConfig = proxyConfig;
        _forwarding = forwarding.Value;
    }

    public Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        document.Paths ??= [];

        foreach (var productManifest in _manifest.Manifests)
        {
            if (!_catalog.TryGet(productManifest.ProductId, out var product) || !product.Enabled)
            {
                // A disabled product is never forwarded, so documenting it would describe a route
                // that answers 404 to everyone.
                continue;
            }

            foreach (var entry in productManifest.Endpoints.OrderBy(e => e.RoutePattern, StringComparer.Ordinal))
            {
                Add(
                    document,
                    product.PathPrefix + entry.RoutePattern,
                    new HttpMethod(entry.Method),
                    BuildOperation(document, product, entry));
            }
        }

        AddApprovedPublicRoutes(document);

        return Task.CompletedTask;
    }

    /// <summary>
    /// Documents the routes deliberately opened to anonymous traffic.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A route is public only when it both declares <c>Nebi.Protected: false</c> and is named in
    /// <c>Forwarding:ApprovedPublicRoutes</c> — the same two facts the startup validator insists
    /// on. Reading both here means the document cannot show an endpoint as anonymous unless the
    /// deployment really has approved it, and cannot quietly omit one it has.
    /// </para>
    /// <para>
    /// They carry an empty security requirement rather than no requirement at all, so "anonymous"
    /// is something the document states rather than something a reader infers from an absence.
    /// </para>
    /// </remarks>
    private void AddApprovedPublicRoutes(OpenApiDocument document)
    {
        var approved = new HashSet<string>(_forwarding.ApprovedPublicRoutes, StringComparer.OrdinalIgnoreCase);

        if (approved.Count == 0)
        {
            return;
        }

        foreach (var route in _proxyConfig.GetConfig().Routes)
        {
            if (!approved.Contains(route.RouteId) || !IsPublic(route) || route.Match?.Path is not { } path)
            {
                continue;
            }

            if (route.Metadata?.TryGetValue(ProductRouteMetadata.ProductId, out var productId) != true ||
                !_catalog.TryGet(productId!, out var product) ||
                !product.Enabled)
            {
                continue;
            }

            // Match.Methods is optional in YARP, where absent means every method. Documenting a
            // probe as a GET is the honest common case; anything explicit is documented as it is.
            var methods = route.Match?.Methods is { Count: > 0 } declared ? declared : ["GET"];

            foreach (var method in methods)
            {
                Add(document, path, new HttpMethod(method), BuildPublicOperation(product, route.RouteId, method, path));
            }
        }
    }

    private static bool IsPublic(RouteConfig route)
        => route.Metadata?.TryGetValue(ProductRouteMetadata.Protected, out var value) == true &&
           string.Equals(value, "false", StringComparison.OrdinalIgnoreCase);

    private static void Add(OpenApiDocument document, string path, HttpMethod method, OpenApiOperation operation)
    {
        if (document.Paths!.TryGetValue(path, out var existing) && existing is OpenApiPathItem item)
        {
            item.Operations ??= [];
            item.Operations[method] = operation;
            return;
        }

        document.Paths[path] = new OpenApiPathItem
        {
            Operations = new Dictionary<HttpMethod, OpenApiOperation> { [method] = operation }
        };
    }

    private static OpenApiOperation BuildPublicOperation(
        Product product,
        string routeId,
        string method,
        string path) => new()
    {
        Tags = new HashSet<OpenApiTagReference> { new("Proxy / " + product.DisplayName) },
        Summary = $"{method} {path} (public)",
        Description =
            $"Forwarded without authentication or an authorization decision. Route `{routeId}` declares " +
            $"`{ProductRouteMetadata.Protected}: false` and is listed in `Forwarding:ApprovedPublicRoutes`; " +
            "startup refuses either one without the other.",
        OperationId = "public-" + routeId,

        // Explicitly empty: this operation requires no scheme, so the UI must not attach a token
        // to it even while a token is held.
        Security = [],
        Responses = new OpenApiResponses
        {
            ["200"] = new OpenApiResponse { Description = "The destination product's own response." },
            ["404"] = new OpenApiResponse { Description = "No route, or an unknown or disabled product." }
        }
    };

    private static OpenApiOperation BuildOperation(
        OpenApiDocument document,
        Product product,
        PermissionManifestEntry entry)
    {
        var parameters = new List<IOpenApiParameter>
        {
            new OpenApiParameter
            {
                Name = "X-Nebi-Active-Organization",
                In = ParameterLocation.Header,
                Required = false,

                // Without an example the UI offers the parameter's own name as the value, and
                // "X-Nebi-Active-Organization: X-Nebi-Active-Organization" is refused as an
                // organization nobody is a member of — a confusing first result for a header
                // whose whole purpose is to name a seeded organization.
                Example = JsonValue.Create(ExampleOrganization),
                Schema = new OpenApiSchema
                {
                    Type = JsonSchemaType.String,
                    Examples = [JsonValue.Create(ExampleOrganization)]
                },
                Description =
                    "The organization to act in, for example `org-a`. Required when the token asserts more " +
                    "than one. The value must be one the token vouches for, and membership is checked again " +
                    "against the access configuration before any decision is made."
            }
        };

        foreach (var parameter in RouteParameters(entry.RoutePattern))
        {
            parameters.Add(new OpenApiParameter
            {
                Name = parameter,
                In = ParameterLocation.Path,
                Required = true,
                Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                Description = Describes(entry, parameter)
            });
        }

        var operation = new OpenApiOperation
        {
            Tags = new HashSet<OpenApiTagReference> { new("Proxy / " + product.DisplayName) },
            Summary = $"{entry.Method} {product.PathPrefix}{entry.RoutePattern}",
            Description = Description(product, entry),
            OperationId = entry.Method.ToLowerInvariant() + "-" + entry.PermissionKey.Replace('.', '-'),
            Parameters = parameters,
            Responses = Responses(),

            // These operations are injected rather than discovered, so the operation transformer
            // that secures the generated endpoints never sees them. Without this the Authorize
            // button would not attach a token to a proxy route and every call from the UI would
            // come back 401 -- correctly, but for a reason that looks like a broken gateway.
            Security = [OpenApiConfiguration.BearerRequirement(document)]
        };

        if (entry.Method is "POST" or "PUT" or "PATCH")
        {
            operation.RequestBody = new OpenApiRequestBody
            {
                Required = false,
                Description = "Forwarded to the product unchanged. The proxy does not read it.",
                Content = new Dictionary<string, OpenApiMediaType>
                {
                    ["application/json"] = new()
                    {
                        Schema = new OpenApiSchema { Type = JsonSchemaType.Object }
                    }
                }
            };
        }

        return operation;
    }

    private static string Description(Product product, PermissionManifestEntry entry)
    {
        var description =
            $"Requires **{entry.PermissionKey}** in the active organization. " +
            $"Product `{product.ProductId}` is configured as {product.AuthorizationMode}.";

        if (entry.ScopeRequirement != ScopeRequirement.None && entry.ResourceTarget is { } target)
        {
            description +=
                $"\n\nScope-bearing: the decision also checks the {entry.ScopeRequirement} target taken from " +
                $"the `{target.Key}` route value against the reach of the grant that carries the permission. " +
                "A target outside that reach is denied with `target_outside_scope`; a grant with no reach " +
                "configured is denied with `no_scope_row`.";
        }

        return description;
    }

    private static string Describes(PermissionManifestEntry entry, string parameter)
        => entry.ResourceTarget is { } target &&
           string.Equals(target.Key, parameter, StringComparison.OrdinalIgnoreCase)
            ? $"The {target.ResourceType} this request acts on. It is evaluated against the scope of the grant."
            : "Route value, forwarded to the product.";

    private static OpenApiResponses Responses() => new()
    {
        ["200"] = Response("Allowed. The response is the destination product's own."),
        ["400"] = Response("Required request context is missing, such as the organization or a scope target."),
        ["401"] = Response("No valid authenticated identity."),
        ["403"] = Response("Authorization denied. The reasonCode says why."),
        ["404"] = Response("No route, or an unknown or disabled product."),
        ["503"] = Response("No authorization decision could be obtained. The request is not forwarded.")
    };

    private static OpenApiResponse Response(string description) => new() { Description = description };

    /// <summary>Pulls the parameter names out of a route pattern, including catch-all segments.</summary>
    private static IEnumerable<string> RouteParameters(string routePattern)
    {
        var start = 0;

        while ((start = routePattern.IndexOf('{', start)) >= 0)
        {
            var end = routePattern.IndexOf('}', start);
            if (end < 0)
            {
                yield break;
            }

            var name = routePattern[(start + 1)..end].TrimStart('*').TrimEnd('?');

            var constraint = name.IndexOf(':');
            if (constraint >= 0)
            {
                name = name[..constraint];
            }

            if (name.Length > 0)
            {
                yield return name;
            }

            start = end + 1;
        }
    }
}
