using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Platform.Core.Application.Features.Brands;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.Brands.RenameBrand;

/// <summary>Renames a brand. Renaming changes no access: scope rows name the brand by identifier.</summary>
public sealed class RenameBrandHandler
{
    private readonly PlatformGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public RenameBrandHandler(PlatformGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<BrandResponse> Handle(
        string actorId,
        string organizationId,
        string brandId,
        RenameBrandCommand command,
        string? correlationId)
    {
        ArgumentNullException.ThrowIfNull(command);

        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<BrandResponse>.From(guard);
        }

        var view = guard.Value!;

        var existing = view.FindBrand(brandId);
        if (existing is null || !Identifiers.Same(existing.OrganizationId, organizationId))
        {
            return OperationResult<BrandResponse>.NotFound("Brand", brandId);
        }

        if (DisplayNames.IsBlank(command.Name))
        {
            return OperationResult<BrandResponse>.Invalid("A brand name is required.");
        }

        var name = DisplayNames.Normalize(command.Name);

        if (view.GetBrands(organizationId).Any(other =>
                !Identifiers.Same(other.BrandId, brandId) && DisplayNames.Same(other.Name, name)))
        {
            return OperationResult<BrandResponse>.Conflict(
                $"Organization {organizationId} already has a brand named '{name}'.");
        }

        var updated = existing with { Name = name };

        var commit = _store.Commit(
            PlatformGuard.Context(actorId, organizationId, null, correlationId),
            draft =>
            {
                var index = draft.Brands.FindIndex(candidate => Identifiers.Same(candidate.BrandId, brandId));
                if (index < 0)
                {
                    return MutationOutcome.Rejected(OperationResult.NotFound("Brand", brandId));
                }

                draft.Brands[index] = updated;

                return MutationOutcome.Changed(new AuditEntry(
                    "brand.renamed", nameof(Brand), brandId, existing.Name, name));
            });

        return commit.Succeeded
            ? OperationResult<BrandResponse>.Success(BrandDescription.Describe(_store.Read(), updated))
            : OperationResult<BrandResponse>.From(commit);
    }
}
