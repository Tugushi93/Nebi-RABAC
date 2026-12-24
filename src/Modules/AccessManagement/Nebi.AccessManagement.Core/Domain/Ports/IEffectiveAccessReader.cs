using Nebi.AccessManagement.Core.Application.Features.Users;

namespace Nebi.AccessManagement.Core.Domain.Ports;

/// <summary>
/// Reads what a user has configured here, and what of it currently works.
/// </summary>
/// <remarks>
/// <para>
/// The two questions are answered by the Authorization module, because the second one is an
/// authorization question: which context conditions hold, in which order, with which reason code,
/// and whether a scope-bearing key has a reach configured on an assignment that carries it.
/// Answering it here would be a second implementation of the policy the engine already owns, and
/// the two would drift.
/// </para>
/// <para>
/// This module cannot reference Authorization — Authorization references it — so the dependency
/// is inverted through this port, exactly as <see cref="IAdministrativeAuthorizer"/> inverts the
/// administrative check. The adapter lives in the Infrastructure layer, which knows both.
/// </para>
/// <para>
/// Authorization is <b>not</b> asked whether this administrator may look. That is this module's
/// own question and <see cref="Application.AccessContextGuard"/> answers it first; the port is
/// only reached once it has.
/// </para>
/// </remarks>
internal interface IEffectiveAccessReader
{
    /// <summary>
    /// The configured and effective permissions of one user in one organization and product,
    /// resolved from a single configuration snapshot.
    /// </summary>
    UserAccessResponse Read(string userId, string organizationId, string productId);
}
