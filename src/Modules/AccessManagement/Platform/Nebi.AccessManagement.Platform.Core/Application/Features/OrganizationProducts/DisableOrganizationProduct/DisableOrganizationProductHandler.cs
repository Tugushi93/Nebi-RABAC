using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationProducts;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationProducts.DisableOrganizationProduct;

/// <summary>
/// Takes a product away from an organization.
/// </summary>
/// <remarks>
/// One status is written and nothing is deleted: the organization groups, roles, assignments and
/// scopes all survive, so re-enabling restores the access that was configured rather than an
/// empty product.
/// </remarks>
public sealed class DisableOrganizationProductHandler
{
    private readonly PlatformGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public DisableOrganizationProductHandler(PlatformGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<OrganizationProductResponse> Handle(
        string actorId,
        string organizationId,
        string productId,
        string? correlationId)
    {
        // The access product carries the administrative permissions themselves. Disabling it
        // would lock the organization administrators out of their own organization with no way
        // back except another platform operation, so it is refused outright.
        if (Identifiers.Same(productId, AdministrativePermissions.AccessProductId))
        {
            return OperationResult<OrganizationProductResponse>.Invalid(
                $"Product '{productId}' carries the administrative permissions and cannot be disabled for an " +
                "organization. Disable the organization instead.");
        }

        return OrganizationProductWriter.SetStatus(
            _guard, _store, actorId, organizationId, productId, EntityStatus.Disabled, correlationId);
    }
}
