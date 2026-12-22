using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Template;

namespace Nebi.Authorization.Proxy.Routing;

/// <summary>
/// The startup snapshot of every product manifest, indexed for request-time lookup.
/// </summary>
/// <remarks>
/// Built once during startup validation and registered as a singleton. Route patterns are parsed
/// and compiled here, so no JSON is deserialized and no pattern is parsed on the request path.
/// </remarks>
public sealed class PermissionManifest
{
    private readonly IReadOnlyDictionary<string, ProductIndex> _byProduct;

    public PermissionManifest(IEnumerable<EndpointPermissionManifest> manifests)
    {
        ArgumentNullException.ThrowIfNull(manifests);

        var byProduct = new Dictionary<string, ProductIndex>(StringComparer.OrdinalIgnoreCase);
        var all = new List<EndpointPermissionManifest>();

        foreach (var manifest in manifests)
        {
            byProduct.Add(manifest.ProductId, new ProductIndex(manifest));
            all.Add(manifest);
        }

        _byProduct = byProduct;
        Manifests = all;
    }

    public IReadOnlyList<EndpointPermissionManifest> Manifests { get; }

    public bool ContainsProduct(string productId) => _byProduct.ContainsKey(productId);

    /// <summary>
    /// Finds the manifest entry for a request. The supplied path is the request path with the
    /// product proxy prefix already removed, so it is expressed in the product route space.
    /// </summary>
    public bool TryMatch(string productId, string method, PathString productLocalPath, out PermissionMatch match)
    {
        match = null!;

        if (!_byProduct.TryGetValue(productId, out var index))
        {
            return false;
        }

        return index.TryMatch(method, productLocalPath, out match);
    }

    private sealed class ProductIndex
    {
        private readonly IReadOnlyDictionary<string, CompiledEntry[]> _byMethod;

        public ProductIndex(EndpointPermissionManifest manifest)
        {
            _byMethod = manifest.Endpoints
                .Select(entry => new CompiledEntry(entry))
                // More literal patterns win over more parameterised ones, so a literal segment
                // beats a route parameter regardless of declaration order in the manifest file.
                .OrderBy(compiled => compiled.ParameterSegments)
                .ThenByDescending(compiled => compiled.Segments)
                .ThenBy(compiled => compiled.Entry.RoutePattern, StringComparer.Ordinal)
                .GroupBy(compiled => compiled.Entry.Method, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.OrdinalIgnoreCase);
        }

        public bool TryMatch(string method, PathString path, out PermissionMatch match)
        {
            match = null!;

            if (!_byMethod.TryGetValue(method, out var candidates))
            {
                return false;
            }

            foreach (var candidate in candidates)
            {
                var routeValues = new RouteValueDictionary();
                if (!candidate.Matcher.TryMatch(path, routeValues))
                {
                    continue;
                }

                match = new PermissionMatch
                {
                    Entry = candidate.Entry,
                    RouteValues = ToStringValues(routeValues)
                };
                return true;
            }

            return false;
        }

        private static IReadOnlyDictionary<string, string?> ToStringValues(RouteValueDictionary values)
        {
            var result = new Dictionary<string, string?>(values.Count, StringComparer.OrdinalIgnoreCase);
            foreach (var pair in values)
            {
                result[pair.Key] = pair.Value?.ToString();
            }

            return result;
        }
    }

    private sealed class CompiledEntry
    {
        public CompiledEntry(PermissionManifestEntry entry)
        {
            Entry = entry;

            var template = TemplateParser.Parse(entry.RoutePattern);
            Matcher = new TemplateMatcher(template, new RouteValueDictionary());
            Segments = template.Segments.Count;
            ParameterSegments = template.Segments.Count(segment => segment.Parts.Any(part => part.IsParameter));
        }

        public PermissionManifestEntry Entry { get; }

        public TemplateMatcher Matcher { get; }

        public int Segments { get; }

        public int ParameterSegments { get; }
    }
}
