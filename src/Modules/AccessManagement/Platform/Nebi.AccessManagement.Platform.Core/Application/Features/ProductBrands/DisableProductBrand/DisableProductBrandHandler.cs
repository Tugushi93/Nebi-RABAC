using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.Platform.Core.Application.Features.ProductBrands;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.ProductBrands.DisableProductBrand;

/// <summary>
/// Takes a brand away from one product of the organization. Denies at once in that product,
/// revokes the explicit Brand scope rows naming it there, and leaves every other product alone.
/// </summary>
public sealed class DisableProductBrandHandler
{
    private readonly PlatformGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public DisableProductBrandHandler(PlatformGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<ProductBrandResponse> Handle(
        string actorId,
        string organizationId,
        string productId,
        string brandId,
        string? correlationId)
        => ProductBrandWriter.SetStatus(
            _guard, _store, actorId, organizationId, productId, brandId, EntityStatus.Disabled, correlationId);
}
