using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Platform.Core.Application.Features.Brands;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.Brands.CreateBrand;

/// <summary>
/// Creates a brand in one organization, optionally available in some of its products at once.
/// </summary>
/// <remarks>
/// A new brand is reached by nobody until an administrator names it in an assignment's scope:
/// explicit Brand rows never widen on their own. The one reach that includes it immediately is
/// an explicit AllBrandsOfOrganization row in a product the brand was given here — that is what
/// the wildcard means, and it was configured as such.
/// </remarks>
public sealed class CreateBrandHandler
{
    private readonly PlatformGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public CreateBrandHandler(PlatformGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<BrandResponse> Handle(
        string actorId,
        string organizationId,
        CreateBrandCommand command,
        string? correlationId)
    {
        ArgumentNullException.ThrowIfNull(command);

        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<BrandResponse>.From(guard);
        }

        var view = guard.Value!;

        if (view.FindOrganization(organizationId) is null)
        {
            return OperationResult<BrandResponse>.NotFound("Organization", organizationId);
        }

        if (DisplayNames.IsBlank(command.Name))
        {
            return OperationResult<BrandResponse>.Invalid("A brand name is required.");
        }

        var name = DisplayNames.Normalize(command.Name);

        if (view.GetBrands(organizationId).Any(existing => DisplayNames.Same(existing.Name, name)))
        {
            return OperationResult<BrandResponse>.Conflict(
                $"Organization {organizationId} already has a brand named '{name}'.");
        }

        var brandId = string.IsNullOrWhiteSpace(command.BrandId)
            ? "brand-" + Guid.NewGuid().ToString("n")[..12]
            : command.BrandId.Trim();

        if (view.FindBrand(brandId) is not null)
        {
            return OperationResult<BrandResponse>.Conflict($"A brand with identifier {brandId} already exists.");
        }

        // Every product named must be one the organization actually has. A brand given to a
        // product the organization was never given would be an availability row nothing reads.
        var productIds = (command.ProductIds ?? [])
            .Select(productId => productId?.Trim() ?? string.Empty)
            .Where(productId => productId.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        foreach (var productId in productIds)
        {
            if (view.FindProduct(productId) is null)
            {
                return OperationResult<BrandResponse>.NotFound("Product", productId);
            }

            if (!view.IsProductEnabledForOrganization(organizationId, productId))
            {
                return OperationResult<BrandResponse>.Invalid(
                    $"Product '{productId}' is not enabled for organization {organizationId}; enable it before " +
                    "giving it a brand.");
            }

            if (view.FindProduct(productId)!.AuthorizationMode != AuthorizationMode.ScopedRbac)
            {
                return OperationResult<BrandResponse>.Invalid(
                    $"Product '{productId}' declares {view.FindProduct(productId)!.AuthorizationMode} and evaluates no Brand scope; a brand " +
                    "cannot be made available in it.");
            }
        }

        var brand = new Brand(brandId, organizationId, name, EntityStatus.Active);

        var commit = _store.Commit(
            PlatformGuard.Context(actorId, organizationId, null, correlationId),
            draft =>
            {
                draft.Brands.Add(brand);
                draft.OrganizationProductBrands.AddRange(productIds.Select(productId =>
                    new OrganizationProductBrand(organizationId, productId, brandId, EntityStatus.Active)));

                return MutationOutcome.Changed(new AuditEntry(
                    "brand.created",
                    nameof(Brand),
                    brandId,
                    NewValue: productIds.Length == 0 ? name : name + " (available in: " + string.Join(", ", productIds) + ")"));
            });

        return commit.Succeeded
            ? OperationResult<BrandResponse>.Success(BrandDescription.Describe(_store.Read(), brand))
            : OperationResult<BrandResponse>.From(commit);
    }
}
