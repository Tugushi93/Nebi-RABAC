using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationProducts;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationProducts.EnableOrganizationProduct;

/// <summary>
/// Gives an organization a product.
/// </summary>
/// <remarks>
/// Idempotent, and provisions the product Default roles in the same commit, so an organization
/// never sees an enabled product it has no roles for.
/// </remarks>
public sealed class EnableOrganizationProductHandler
{
    private readonly PlatformGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public EnableOrganizationProductHandler(PlatformGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<OrganizationProductResponse> Handle(
        string actorId,
        string organizationId,
        string productId,
        string? correlationId)
        => OrganizationProductWriter.SetStatus(
            _guard, _store, actorId, organizationId, productId, EntityStatus.Active, correlationId);
}
