using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Routing.Template;
using Nebi.Authorization.Proxy.Routing;

namespace Nebi.Authorization.Configuration;

/// <summary>
/// Validates the Endpoint Permission Manifests and turns them into the immutable, pre-compiled
/// startup snapshot used on the request path.
/// </summary>
public static partial class PermissionManifestFactory
{
    private static readonly string[] SupportedMethods =
        ["GET", "POST", "PUT", "PATCH", "DELETE", "HEAD", "OPTIONS"];

    public static PermissionManifest Create(PermissionManifestOptions options, ProductCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(catalog);

        var errors = new List<string>();
        var manifests = new List<EndpointPermissionManifest>();

        foreach (var (key, manifest) in options.PermissionManifests)
        {
            var label = "PermissionManifests:" + key;

            if (string.IsNullOrWhiteSpace(manifest.ProductId) ||
                !string.Equals(key, manifest.ProductId, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"{label}: the configuration key does not match ProductId '{manifest.ProductId}'.");
                continue;
            }

            if (!catalog.TryGet(manifest.ProductId, out var product))
            {
                errors.Add($"{label}: no product with this identifier is configured in products.json.");
                continue;
            }

            if (string.IsNullOrWhiteSpace(manifest.ManifestVersion))
            {
                errors.Add($"{label}: ManifestVersion is required so a deployment can be traced to its manifest.");
                continue;
            }

            if (manifest.Endpoints.Count == 0)
            {
                errors.Add($"{label}: the manifest declares no endpoints, so no route of this product can be forwarded.");
                continue;
            }

            var entries = BuildEntries(label, manifest, product, errors);
            manifests.Add(new EndpointPermissionManifest(product.ProductId, manifest.ManifestVersion!, entries));
        }

        if (errors.Count > 0)
        {
            throw new ProxyConfigurationException("Invalid permission manifest configuration (permissions.json):", errors);
        }

        return new PermissionManifest(manifests);
    }

    private static List<PermissionManifestEntry> BuildEntries(
        string label,
        ProductManifestOptions manifest,
        Product product,
        List<string> errors)
    {
        var entries = new List<PermissionManifestEntry>(manifest.Endpoints.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var index = 0; index < manifest.Endpoints.Count; index++)
        {
            var endpoint = manifest.Endpoints[index];
            var entryLabel = $"{label}:Endpoints[{index}]";

            var method = endpoint.Method?.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(method) || !SupportedMethods.Contains(method))
            {
                errors.Add($"{entryLabel}: Method '{endpoint.Method ?? "(missing)"}' is not a supported HTTP method.");
                continue;
            }

            if (!TryValidateRoutePattern(endpoint.RoutePattern, entryLabel, errors, out var routePattern, out var parameters))
            {
                continue;
            }

            if (!seen.Add(method + " " + routePattern))
            {
                errors.Add($"{entryLabel}: duplicate declaration of '{method} {routePattern}'.");
                continue;
            }

            if (string.IsNullOrWhiteSpace(endpoint.PermissionKey) || !PermissionKeyPattern().IsMatch(endpoint.PermissionKey))
            {
                errors.Add(
                    $"{entryLabel}: PermissionKey '{endpoint.PermissionKey ?? "(missing)"}' is not a valid key. " +
                    "Keys are stable, dotted identifiers declared in product code, for example 'hr.vacation.approve'.");
                continue;
            }

            if (!TryParseScope(endpoint.ScopeRequirement, out var scope))
            {
                errors.Add(
                    $"{entryLabel}: ScopeRequirement '{endpoint.ScopeRequirement ?? "(missing)"}' is not supported. " +
                    $"Expected one of: {string.Join(", ", Enum.GetNames<ScopeRequirement>())}.");
                continue;
            }

            if (scope != ScopeRequirement.None && product.AuthorizationMode != AuthorizationMode.ScopedRbac)
            {
                errors.Add(
                    $"{entryLabel}: declares ScopeRequirement '{scope}' but product '{product.ProductId}' is " +
                    $"configured as {product.AuthorizationMode}. Scope requirements need ScopedRbac.");
                continue;
            }

            var target = ValidateResourceTarget(endpoint, entryLabel, scope, parameters, errors);
            if (scope != ScopeRequirement.None && target is null)
            {
                continue;
            }

            entries.Add(new PermissionManifestEntry
            {
                ProductId = product.ProductId,
                Method = method,
                RoutePattern = routePattern,
                PermissionKey = endpoint.PermissionKey!.Trim(),
                ScopeRequirement = scope,
                ResourceTarget = target
            });
        }

        return entries;
    }

    private static ResourceTargetDescriptor? ValidateResourceTarget(
        EndpointPermissionOptions endpoint,
        string entryLabel,
        ScopeRequirement scope,
        IReadOnlySet<string> routeParameters,
        List<string> errors)
    {
        if (scope == ScopeRequirement.None)
        {
            if (endpoint.ResourceTarget is not null)
            {
                errors.Add(
                    $"{entryLabel}: a ResourceTarget is declared but ScopeRequirement is None. " +
                    "Remove one of the two so the intent is unambiguous.");
            }

            return null;
        }

        if (endpoint.ResourceTarget is null)
        {
            errors.Add($"{entryLabel}: ScopeRequirement '{scope}' requires a ResourceTarget.");
            return null;
        }

        var target = endpoint.ResourceTarget;
        var valid = true;

        if (string.IsNullOrWhiteSpace(target.ResourceType))
        {
            errors.Add($"{entryLabel}: ResourceTarget.ResourceType is required.");
            valid = false;
        }

        if (!Enum.TryParse<ResourceTargetSource>(target.Source, ignoreCase: true, out var source) ||
            source != ResourceTargetSource.Route)
        {
            errors.Add(
                $"{entryLabel}: ResourceTarget.Source '{target.Source ?? "(missing)"}' is not supported. " +
                "This phase resolves resource identifiers from route values only.");
            valid = false;
        }

        if (string.IsNullOrWhiteSpace(target.Key))
        {
            errors.Add($"{entryLabel}: ResourceTarget.Key is required.");
            valid = false;
        }
        else if (!routeParameters.Contains(target.Key.Trim()))
        {
            errors.Add(
                $"{entryLabel}: ResourceTarget.Key '{target.Key}' is not a parameter of route pattern " +
                $"'{endpoint.RoutePattern}'. The identifier could never be resolved at runtime.");
            valid = false;
        }

        if (!valid)
        {
            return null;
        }

        return new ResourceTargetDescriptor
        {
            ResourceType = target.ResourceType!.Trim(),
            Source = ResourceTargetSource.Route,
            Key = target.Key!.Trim()
        };
    }

    private static bool TryValidateRoutePattern(
        string? value,
        string entryLabel,
        List<string> errors,
        out string routePattern,
        out IReadOnlySet<string> parameters)
    {
        routePattern = string.Empty;
        parameters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add($"{entryLabel}: RoutePattern is required.");
            return false;
        }

        var trimmed = value.Trim();
        if (!trimmed.StartsWith('/'))
        {
            errors.Add($"{entryLabel}: RoutePattern '{trimmed}' must start with '/'.");
            return false;
        }

        try
        {
            var template = TemplateParser.Parse(trimmed);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var parameter in template.Parameters)
            {
                if (parameter.Name is not null)
                {
                    names.Add(parameter.Name);
                }
            }

            parameters = names;
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException)
        {
            errors.Add($"{entryLabel}: RoutePattern '{trimmed}' is not a valid route pattern. {exception.Message}");
            return false;
        }

        routePattern = trimmed;
        return true;
    }

    private static bool TryParseScope(string? value, out ScopeRequirement scope)
    {
        scope = default;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return char.IsLetter(value[0]) &&
               Enum.TryParse(value, ignoreCase: true, out scope) &&
               Enum.IsDefined(scope);
    }

    [GeneratedRegex(@"^[a-zA-Z0-9][a-zA-Z0-9_-]*(\.[a-zA-Z0-9_-]+)+$", RegexOptions.CultureInvariant)]
    private static partial Regex PermissionKeyPattern();
}
