using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Platform.Core.Application.Features.Brands;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.Brands.SetBrandStatus;

/// <summary>
/// Switches a brand off, or back on, platform-wide for its organization.
/// </summary>
/// <remarks>
/// <para>
/// Disabling denies every decision on the brand at once, in every product, through every row —
/// the engine checks availability before it reads a single scope row. In the same commit, every
/// explicit Brand scope row naming the brand is revoked, so that enabling the brand again does
/// not silently restore a reach nobody reconsidered; explicit reaches are reassigned on purpose.
/// AllBrandsOfOrganization rows stay, because they mean "whatever is available" and resume
/// covering the brand the moment it is available again.
/// </para>
/// <para>
/// Availability rows per product are left exactly as they were: which products the brand is in
/// is a separate fact, and re-enabling the brand restores it in the same products.
/// </para>
/// </remarks>
public sealed class SetBrandStatusHandler
{
    private readonly PlatformGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public SetBrandStatusHandler(PlatformGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<BrandResponse> Handle(
        string actorId,
        string organizationId,
        string brandId,
        SetBrandStatusCommand command,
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

        var existing = view.FindBrand(brandId);
        if (existing is null || !Identifiers.Same(existing.OrganizationId, organizationId))
        {
            return OperationResult<BrandResponse>.NotFound("Brand", brandId);
        }

        var status = command.Enabled ? EntityStatus.Active : EntityStatus.Disabled;

        // Already in the requested state: nothing to change and nothing to record. A second
        // "switch off" must not revoke again or write a second audit entry.
        if (existing.Status == status)
        {
            return OperationResult<BrandResponse>.Success(BrandDescription.Describe(view, existing));
        }

        var updated = existing with { Status = status };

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

                var revoked = command.Enabled
                    ? []
                    : BrandDescription.RevokeExplicitBrandScopes(draft, organizationId, brandId, productId: null);

                return MutationOutcome.Changed(new AuditEntry(
                    command.Enabled ? "brand.enabled" : "brand.disabled",
                    nameof(Brand),
                    brandId,
                    existing.Status.ToString(),
                    status + (command.Enabled ? string.Empty : "; " + BrandDescription.DescribeRevocation(revoked))));
            });

        return commit.Succeeded
            ? OperationResult<BrandResponse>.Success(BrandDescription.Describe(_store.Read(), updated))
            : OperationResult<BrandResponse>.From(commit);
    }
}
