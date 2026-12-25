using Nebi.AccessManagement.MockData.Domain;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.Brands;
using Nebi.AccessManagement.Platform.Core.Application.Features.ProductBrands;

namespace Nebi.AccessManagement.Platform.Core.Application.Abstractions;

/// <summary>
/// How a brand is described to a caller, and what disabling one leaves behind.
/// </summary>
internal static class BrandDescription
{
    public static BrandResponse Describe(AccessConfigurationView view, Brand brand)
    {
        var products = view.Tables.OrganizationProductBrands
            .Where(link =>
                Identifiers.Same(link.OrganizationId, brand.OrganizationId) &&
                Identifiers.Same(link.BrandId, brand.BrandId))
            .OrderBy(link => link.ProductId, StringComparer.Ordinal)
            .Select(link => new BrandProductResponse(
                link.ProductId,
                link.Status.ToString(),
                IsAvailable(view, brand, link)))
            .ToArray();

        return new BrandResponse(brand.BrandId, brand.OrganizationId, brand.Name, brand.Status.ToString(), products);
    }

    public static ProductBrandResponse DescribeInProduct(AccessConfigurationView view, Brand brand, string productId)
    {
        var link = view.FindOrganizationProductBrand(brand.OrganizationId, productId, brand.BrandId);

        return new ProductBrandResponse(
            brand.OrganizationId,
            productId,
            brand.BrandId,
            brand.Name,
            brand.Status.ToString(),
            link?.Status.ToString(),
            link is not null && IsAvailable(view, brand, link));
    }

    /// <summary>
    /// What a decision requires: brand active, availability row active, and the organization's
    /// subscription to the product active.
    /// </summary>
    private static bool IsAvailable(AccessConfigurationView view, Brand brand, OrganizationProductBrand link)
        => view.IsBrandAvailable(brand.OrganizationId, link.ProductId, brand.BrandId) &&
           view.IsProductEnabledForOrganization(brand.OrganizationId, link.ProductId);

    /// <summary>
    /// Removes every explicit Brand scope row that names the brand on assignments of the given
    /// product — or of every product when <paramref name="productId"/> is <c>null</c> — and
    /// describes what was removed, for the audit record.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The conservative reactivation policy. A disabled brand is unreachable at once through the
    /// availability check alone; the rows are revoked as well so that enabling the brand again
    /// does not silently hand back a reach nobody reconsidered. An administrator reassigns it on
    /// purpose. AllBrandsOfOrganization rows are left alone: they are a wildcard over whatever is
    /// available, which is exactly the semantics an administrator chose by configuring one.
    /// </para>
    /// <para>
    /// Only rows of assignments whose group belongs to the brand's organization can name it,
    /// because the validator refuses a row naming another organization's brand; the organization
    /// filter is kept so that the statement holds even if that ever changes.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<string> RevokeExplicitBrandScopes(
        AccessConfigurationDraft draft,
        string organizationId,
        string brandId,
        string? productId)
    {
        var groups = draft.Groups.ToDictionary(group => group.GroupId, StringComparer.OrdinalIgnoreCase);

        var affected = draft.Assignments
            .Where(assignment =>
                Identifiers.Same(assignment.OrganizationId, organizationId) &&
                groups.TryGetValue(assignment.GroupId, out var group) &&
                (productId is null || Identifiers.Same(group.ProductId, productId)))
            .Select(assignment => assignment.AssignmentId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var revoked = draft.AssignmentScopes
            .Where(scope =>
                scope.Kind == ScopeKind.Brand &&
                Identifiers.Same(scope.Value, brandId) &&
                affected.Contains(scope.AssignmentId))
            .OrderBy(scope => scope.AssignmentId, StringComparer.Ordinal)
            .ThenBy(scope => scope.AssignmentScopeId, StringComparer.Ordinal)
            .ToArray();

        var ids = revoked.Select(scope => scope.AssignmentScopeId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        draft.AssignmentScopes.RemoveAll(scope => ids.Contains(scope.AssignmentScopeId));

        return [.. revoked.Select(scope => scope.AssignmentId + "/" + scope.AssignmentScopeId)];
    }

    public static string DescribeRevocation(IReadOnlyList<string> revoked)
        => revoked.Count == 0
            ? "no explicit Brand scope rows revoked"
            : "revoked explicit Brand scope rows: " + string.Join(", ", revoked);
}
