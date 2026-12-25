using Nebi.AccessManagement.Tikito.Core.Application.Features.Users;
using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Tikito.Core.Application;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Users.GetUserAccess;

/// <summary>
/// What one user has configured in Tikito and this organization, and what of it currently works.
/// </summary>
/// <remarks>
/// <para>
/// The handler owns two things and delegates the third. It decides whether the <em>caller</em>
/// may look, through <see cref="AccessContextGuard"/>, and whether the subject exists at all.
/// What the subject has, and what of it is currently usable, is an authorization question, and it
/// is answered by the Authorization module through <see cref="IEffectiveAccessReader"/>.
/// </para>
/// <para>
/// That split is the point. Which context conditions hold, in which order, and with which reason
/// code is policy the decision engine already owns; a second implementation here would be a
/// second engine, and the two would eventually disagree about something that matters. The engine
/// resolves the whole response from one snapshot, so the configured list, the effective list and
/// the assignments can never contradict one another.
/// </para>
/// <para>
/// The engine is asked about the <b>subject</b>, never about the caller right to ask. Those are
/// different questions and the guard above has already answered the second one: an administrator
/// inspecting somebody else access neither needs nor inherits that person permissions.
/// </para>
/// </remarks>
public sealed class GetUserAccessHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IEffectiveAccessReader _effectiveAccess;

    public GetUserAccessHandler(AccessContextGuard guard, IEffectiveAccessReader effectiveAccess)
    {
        _guard = guard;
        _effectiveAccess = effectiveAccess;
    }

    public OperationResult<UserAccessResponse> Handle(TikitoRequestContext context, string userId)
    {
        ArgumentNullException.ThrowIfNull(context);

        var guard = _guard.Require(context, AdministrativePermissions.DirectoryRead);
        if (!guard.Succeeded)
        {
            return OperationResult<UserAccessResponse>.From(guard);
        }

        // A user who does not exist is not a user who holds nothing. Reported as not found so an
        // administrator learns they mistyped the identifier rather than that somebody has no
        // access.
        if (guard.Value!.FindUser(userId) is null)
        {
            return OperationResult<UserAccessResponse>.NotFound("User", userId);
        }

        return OperationResult<UserAccessResponse>.Success(
            _effectiveAccess.Read(userId, context.OrganizationId, context.ProductId));
    }
}
