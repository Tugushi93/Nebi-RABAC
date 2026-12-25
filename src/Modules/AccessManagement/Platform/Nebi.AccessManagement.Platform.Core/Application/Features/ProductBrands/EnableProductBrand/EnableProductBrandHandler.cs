using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.Core.Application;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Platform.Core.Application.Features.ProductBrands;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.ProductBrands.EnableProductBrand;

/// <summary>Makes a brand of the organization available in one of its Scoped RBAC products.</summary>
public sealed class EnableProductBrandHandler
{
    private readonly PlatformGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public EnableProductBrandHandler(PlatformGuard guard, IAccessConfigurationStore store)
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
            _guard, _store, actorId, organizationId, productId, brandId, EntityStatus.Active, correlationId);
}
