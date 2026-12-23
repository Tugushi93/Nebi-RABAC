using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.PublicContracts;

namespace Nebi.AccessManagement.Core.Application.Features.Platform;

public sealed record CreateOrganizationRequest(string Name, string? OrganizationId = null);

public sealed record RenameOrganizationRequest(string Name);

public sealed record SetOrganizationStatusRequest(bool Enabled);

/// <summary>Reads and writes the organization register. Platform authority only.</summary>
internal sealed class OrganizationAdministrationHandler
{
    private readonly PlatformGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public OrganizationAdministrationHandler(PlatformGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<IReadOnlyList<PlatformOrganizationResponse>> List(string actorId, string? correlationId)
    {
        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<IReadOnlyList<PlatformOrganizationResponse>>.From(guard);
        }

        var view = guard.Value!;

        // Unfiltered: the whole point of the platform tier is that it is not scoped to one
        // organization. The ordinary /api/access-management/organizations/list stays filtered.
        var organizations = view.Organizations
            .OrderBy(organization => organization.OrganizationId, StringComparer.Ordinal)
            .Select(organization => Describe(view, organization))
            .ToArray();

        return OperationResult<IReadOnlyList<PlatformOrganizationResponse>>.Success(organizations);
    }

    public OperationResult<PlatformOrganizationResponse> Get(string actorId, string organizationId)
    {
        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<PlatformOrganizationResponse>.From(guard);
        }

        var view = guard.Value!;
        var organization = view.FindOrganization(organizationId);

        return organization is null
            ? OperationResult<PlatformOrganizationResponse>.NotFound("Organization", organizationId)
            : OperationResult<PlatformOrganizationResponse>.Success(Describe(view, organization));
    }

    /// <summary>
    /// Registers an organization, and makes it administrable in the same commit.
    /// </summary>
    /// <remarks>
    /// The access product is enabled and its Default roles are provisioned here, atomically.
    /// Without that an organization would exist with no way to administer it, and the first
    /// administrator could never be appointed — administration would depend on a business
    /// product subscription that does not exist yet.
    /// </remarks>
    public OperationResult<PlatformOrganizationResponse> Create(
        string actorId,
        CreateOrganizationRequest request,
        string? correlationId)
    {
        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<PlatformOrganizationResponse>.From(guard);
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return OperationResult<PlatformOrganizationResponse>.Invalid("An organization name is required.");
        }

        var view = guard.Value!;
        var organizationId = string.IsNullOrWhiteSpace(request.OrganizationId)
            ? "org-" + Guid.NewGuid().ToString("n")[..8]
            : request.OrganizationId.Trim();

        if (view.FindOrganization(organizationId) is not null)
        {
            return OperationResult<PlatformOrganizationResponse>.Conflict(
                $"An organization with identifier {organizationId} already exists.");
        }

        var organization = new Organization(organizationId, request.Name.Trim(), EntityStatus.Active);

        var commit = _store.Commit(
            PlatformGuard.Context(actorId, organizationId, AdministrativePermissions.AccessProductId, correlationId),
            draft =>
            {
                draft.Organizations.Add(organization);

                draft.OrganizationProducts.Add(new OrganizationProduct(
                    organizationId, AdministrativePermissions.AccessProductId, EntityStatus.Active));

                DefaultRoleProvisioning.Provision(draft, organizationId, AdministrativePermissions.AccessProductId);

                return MutationOutcome.Changed(new AuditEntry(
                    "organization.created", nameof(Organization), organizationId, NewValue: organization.Name));
            });

        if (!commit.Succeeded)
        {
            return OperationResult<PlatformOrganizationResponse>.From(commit);
        }

        return OperationResult<PlatformOrganizationResponse>.Success(Describe(_store.Read(), organization));
    }

    public OperationResult<PlatformOrganizationResponse> Rename(
        string actorId,
        string organizationId,
        RenameOrganizationRequest request,
        string? correlationId)
    {
        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<PlatformOrganizationResponse>.From(guard);
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return OperationResult<PlatformOrganizationResponse>.Invalid("An organization name is required.");
        }

        var existing = guard.Value!.FindOrganization(organizationId);
        if (existing is null)
        {
            return OperationResult<PlatformOrganizationResponse>.NotFound("Organization", organizationId);
        }

        var updated = existing with { Name = request.Name.Trim() };

        var commit = Replace(actorId, organizationId, updated, correlationId, new AuditEntry(
            "organization.updated", nameof(Organization), organizationId, existing.Name, updated.Name));

        return commit.Succeeded
            ? OperationResult<PlatformOrganizationResponse>.Success(Describe(_store.Read(), updated))
            : OperationResult<PlatformOrganizationResponse>.From(commit);
    }

    /// <summary>
    /// Enables or disables an organization.
    /// </summary>
    /// <remarks>
    /// Disabling denies every decision in it immediately and deletes nothing, so enabling it
    /// again restores exactly the access that was configured. Recovery is why a platform
    /// administrator is allowed to administer a disabled organization at all.
    /// </remarks>
    public OperationResult<PlatformOrganizationResponse> SetStatus(
        string actorId,
        string organizationId,
        SetOrganizationStatusRequest request,
        string? correlationId)
    {
        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<PlatformOrganizationResponse>.From(guard);
        }

        var existing = guard.Value!.FindOrganization(organizationId);
        if (existing is null)
        {
            return OperationResult<PlatformOrganizationResponse>.NotFound("Organization", organizationId);
        }

        var status = request.Enabled ? EntityStatus.Active : EntityStatus.Disabled;
        var updated = existing with { Status = status };

        var commit = Replace(actorId, organizationId, updated, correlationId, new AuditEntry(
            request.Enabled ? "organization.enabled" : "organization.disabled",
            nameof(Organization),
            organizationId,
            existing.Status.ToString(),
            status.ToString()));

        return commit.Succeeded
            ? OperationResult<PlatformOrganizationResponse>.Success(Describe(_store.Read(), updated))
            : OperationResult<PlatformOrganizationResponse>.From(commit);
    }

    private OperationResult Replace(
        string actorId,
        string organizationId,
        Organization updated,
        string? correlationId,
        AuditEntry audit)
        => _store.Commit(
            PlatformGuard.Context(actorId, organizationId, AdministrativePermissions.AccessProductId, correlationId),
            draft =>
            {
                var index = draft.Organizations.FindIndex(candidate =>
                    string.Equals(candidate.OrganizationId, organizationId, StringComparison.OrdinalIgnoreCase));

                if (index < 0)
                {
                    return MutationOutcome.Rejected(OperationResult.NotFound("Organization", organizationId));
                }

                draft.Organizations[index] = updated;
                return MutationOutcome.Changed(audit);
            });

    internal static PlatformOrganizationResponse Describe(AccessConfigurationView view, Organization organization)
    {
        var enabled = view
            .GetOrganizationProducts(organization.OrganizationId)
            .Where(link => link.Status == EntityStatus.Active)
            .Select(link => link.ProductId)
            .OrderBy(productId => productId, StringComparer.Ordinal)
            .ToArray();

        return new PlatformOrganizationResponse(
            organization.OrganizationId,
            organization.Name,
            organization.Status.ToString(),
            enabled,
            OrganizationAdministratorHandler.AdministratorUserIds(view, organization.OrganizationId));
    }
}
