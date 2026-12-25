using Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.AccessManagement.Platform.Core.Application.Integrations;

/// <summary>
/// Product-specific scope behaviour.
/// </summary>
/// <remarks>
/// <para>
/// Almost nothing in this module is product-specific: groups, roles, permissions, members and
/// assignments work the same way for HR, CRM, Chat, Ticketing or anything added later, which is
/// why there is one set of handlers rather than one per product.
/// </para>
/// <para>
/// Scope is the exception, and only because the scope kinds a product can express depend on the
/// data that product actually has. Department and Self mean something where there are employee
/// records; they mean nothing where there are not. This is the seam for that difference, and it
/// exists because the difference is real, not to give each product a folder.
/// </para>
/// </remarks>
public interface IProductScopeIntegration
{
    string ProductId { get; }

    /// <summary>The scope kinds this product can express. An empty set means scope is not configurable.</summary>
    IReadOnlySet<ScopeKind> SupportedScopeKinds { get; }
}

/// <summary>
/// Finds the integration for a product, if there is one.
/// </summary>
/// <remarks>
/// A ScopedRbac product with no integration can hold scope-bearing permissions but cannot have
/// scope configured, so every such decision ends in no_scope_row. Reporting that when the scope
/// is configured is more useful than letting every request discover it later.
/// </remarks>
public sealed class ProductIntegrationRegistry
{
    private readonly IReadOnlyDictionary<string, IProductScopeIntegration> _scopeIntegrations;

    public ProductIntegrationRegistry(IEnumerable<IProductScopeIntegration> scopeIntegrations)
    {
        ArgumentNullException.ThrowIfNull(scopeIntegrations);

        _scopeIntegrations = scopeIntegrations.ToDictionary(
            integration => integration.ProductId,
            StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlySet<ScopeKind> SupportedScopeKinds(string productId)
        => _scopeIntegrations.TryGetValue(productId, out var integration)
            ? integration.SupportedScopeKinds
            : new HashSet<ScopeKind>();
}
