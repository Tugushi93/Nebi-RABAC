using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;

namespace Nebi.AccessManagement.Platform.Core.Application.Abstractions;

/// <summary>
/// The platform administrative tier: the one authority above the organization.
/// </summary>
/// <remarks>
/// <para>
/// Platform authority is <b>administrative</b>. It lets its holder configure any organization:
/// create one, enable a product for it, appoint its administrators, without being a member of it.
/// It is not a universal bypass. The decision engine never reads
/// <see cref="AccessConfigurationView.IsPlatformAdministrator"/>, so a platform administrator
/// holds no business permission in any product except through an ordinary group, like anyone
/// else.
/// </para>
/// <para>
/// It is explicit trusted configuration, a <see cref="PlatformAdministrator"/> row, not a claim,
/// a caller-supplied flag or a name match. Only another platform administrator can write that
/// table, and no ordinary role or group operation can reach it.
/// </para>
/// </remarks>
public sealed class PlatformGuard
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
    /// The target organization, not the actor own, because a platform administrator has none.
    /// This is what makes a change to organization B readable in organization B audit trail
    /// rather than invisible there.
    /// </remarks>
    public static CommitContext Context(string actorId, string? organizationId, string? productId, string? correlationId)
        => new(actorId, productId, organizationId, correlationId);
}
