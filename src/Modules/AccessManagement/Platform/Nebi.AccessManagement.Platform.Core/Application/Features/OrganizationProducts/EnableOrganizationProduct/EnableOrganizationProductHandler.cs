using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.Core.Application;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.Domain.Services;
using Nebi.AccessManagement.Core.PublicContracts;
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
