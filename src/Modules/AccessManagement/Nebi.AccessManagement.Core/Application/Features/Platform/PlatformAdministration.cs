using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.PublicContracts;

namespace Nebi.AccessManagement.Core.Application.Features.Platform;

/// <summary>
/// The platform administrative tier: the one authority above the organization.
/// </summary>
/// <remarks>
/// <para>
/// Platform authority is <b>administrative</b>. It lets its holder configure any organization —
/// create one, enable a product for it, appoint its administrators — without being a member of
/// it. It is not a universal bypass: the decision engine never reads
/// <see cref="AccessConfigurationView.IsPlatformAdministrator"/>, so a platform administrator
/// holds no HR, CRM or Chat permission anywhere except through an ordinary group, like anyone
/// else.
/// </para>
/// <para>
/// It is explicit trusted configuration — a <see cref="PlatformAdministrator"/> row — not a
/// claim, a caller-supplied flag or a name match. Only another platform administrator can write
/// that table, and no ordinary role or group operation can reach it.
/// </para>
/// </remarks>
internal sealed class PlatformGuard
{
    private readonly IAccessConfigurationStore _store;

    public PlatformGuard(IAccessConfigurationStore store) => _store = store;

    public OperationResult<AccessConfigurationView> Require(string? actorId)
    {
        if (string.IsNullOrWhiteSpace(actorId))
        {
            return OperationResult<AccessConfigurationView>.Failure(
                OperationErrorCodes.Unauthenticated,
                "The request carried no authenticated actor.");
        }

        var view = _store.Read();

        // The refusal says what is missing and nothing about who does hold it.
        return view.IsPlatformAdministrator(actorId)
            ? OperationResult<AccessConfigurationView>.Success(view)
            : OperationResult<AccessConfigurationView>.Forbidden(
                "This operation requires platform administrative authority.");
    }

    /// <summary>The commit context for a platform change, filed against the organization it targets.</summary>
    /// <remarks>
    /// The target organization, not the actor's — a platform administrator has none. This is what
    /// makes a change to organization B readable in organization B's audit trail rather than
    /// invisible there.
    /// </remarks>
    public static CommitContext Context(string actorId, string? organizationId, string? productId, string? correlationId)
        => new(actorId, productId, organizationId, correlationId);
}

// ---- responses ---------------------------------------------------------------------------------

public sealed record PlatformOrganizationResponse(
    string OrganizationId,
    string Name,
    string Status,
    IReadOnlyList<string> EnabledProductIds,
    IReadOnlyList<string> AdministratorUserIds);

public sealed record OrganizationProductResponse(
    string OrganizationId,
    string ProductId,
    string ProductName,
    string AuthorizationMode,
    string ProductStatus,
    string Status,
    bool Available);

public sealed record RoleTemplateResponse(
    string TemplateRoleId,
    string ProductId,
    string Name,
    IReadOnlyList<string> PermissionKeys);

public sealed record OrganizationAdministratorResponse(
    string UserId,
    string DisplayName,
    string Status,
    bool ActiveOrganizationMember);
