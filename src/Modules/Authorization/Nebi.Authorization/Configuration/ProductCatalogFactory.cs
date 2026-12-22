using Nebi.Authorization.Proxy.Routing;


namespace Nebi.Authorization.Configuration;

/// <summary>
/// Validates <c>products.json</c> and turns it into the immutable startup snapshot used on the
/// request path.
/// </summary>
public static class ProductCatalogFactory
{
    public static ProductCatalog Create(ProductCatalogOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var errors = new List<string>();
        var products = new List<Product>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenPrefixes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (options.Products.Count == 0)
        {
            errors.Add("No products are configured. The proxy has nothing to protect.");
        }

        foreach (var (key, product) in options.Products)
        {
            var label = "Products:" + key;

            if (string.IsNullOrWhiteSpace(key))
            {
                errors.Add("A product is configured under an empty key.");
                continue;
            }

            if (string.IsNullOrWhiteSpace(product.ProductId))
            {
                errors.Add($"{label}: ProductId is required.");
                continue;
            }

            if (!string.Equals(key, product.ProductId, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"{label}: the configuration key does not match ProductId '{product.ProductId}'.");
                continue;
            }

            if (!seenIds.Add(product.ProductId))
            {
                errors.Add($"{label}: duplicate ProductId '{product.ProductId}'.");
                continue;
            }

            if (!TryParseMode(product.AuthorizationMode, out var mode))
            {
                errors.Add(
                    $"{label}: AuthorizationMode '{product.AuthorizationMode ?? "(missing)"}' is not supported. " +
                    $"Expected one of: {string.Join(", ", Enum.GetNames<AuthorizationMode>())}.");
                continue;
            }

            if (product.Enabled is null)
            {
                errors.Add($"{label}: Enabled is required and must be stated explicitly.");
                continue;
            }

            if (!TryValidatePathPrefix(product.PathPrefix, label, errors, out var pathPrefix))
            {
                continue;
            }

            if (seenPrefixes.TryGetValue(pathPrefix, out var owner))
            {
                errors.Add($"{label}: PathPrefix '{pathPrefix}' is already used by product '{owner}'.");
                continue;
            }

            foreach (var (existingPrefix, existingOwner) in seenPrefixes)
            {
                if (IsSegmentPrefixOf(existingPrefix, pathPrefix) || IsSegmentPrefixOf(pathPrefix, existingPrefix))
                {
                    errors.Add(
                        $"{label}: PathPrefix '{pathPrefix}' overlaps with '{existingPrefix}' of product " +
                        $"'{existingOwner}'. Overlapping prefixes make product resolution ambiguous.");
                }
            }

            seenPrefixes[pathPrefix] = product.ProductId;

            products.Add(new Product
            {
                ProductId = product.ProductId,
                DisplayName = string.IsNullOrWhiteSpace(product.DisplayName) ? product.ProductId : product.DisplayName,
                AuthorizationMode = mode,
                Enabled = product.Enabled.Value,
                PathPrefix = pathPrefix
            });
        }

        if (errors.Count > 0)
        {
            throw new ProxyConfigurationException("Invalid product configuration (products.json):", errors);
        }

        return new ProductCatalog(products);
    }

    private static bool TryParseMode(string? value, out AuthorizationMode mode)
    {
        mode = default;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        // Numeric values are rejected deliberately: an out-of-range number would parse into an
        // undefined enum value and silently change which strategy a product is evaluated with.
        if (!Enum.TryParse(value, ignoreCase: true, out mode) || !Enum.IsDefined(mode))
        {
            return false;
        }

        return char.IsLetter(value[0]);
    }

    private static bool TryValidatePathPrefix(string? value, string label, List<string> errors, out string pathPrefix)
    {
        pathPrefix = string.Empty;

        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add($"{label}: PathPrefix is required, for example '/hr'.");
            return false;
        }

        var trimmed = value.Trim();

        if (!trimmed.StartsWith('/') || trimmed.Length < 2)
        {
            errors.Add($"{label}: PathPrefix '{trimmed}' must start with '/' and name at least one segment.");
            return false;
        }

        if (trimmed.EndsWith('/'))
        {
            errors.Add($"{label}: PathPrefix '{trimmed}' must not end with '/'.");
            return false;
        }

        if (trimmed.Contains('{') || trimmed.Contains('}'))
        {
            errors.Add($"{label}: PathPrefix '{trimmed}' must be a literal path, not a route pattern.");
            return false;
        }

        pathPrefix = trimmed;
        return true;
    }

    private static bool IsSegmentPrefixOf(string candidate, string other)
        => other.Length > candidate.Length &&
           other.StartsWith(candidate, StringComparison.OrdinalIgnoreCase) &&
           other[candidate.Length] == '/';
}
