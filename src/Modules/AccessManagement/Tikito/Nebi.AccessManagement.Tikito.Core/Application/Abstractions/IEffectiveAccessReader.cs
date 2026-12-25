using Nebi.AccessManagement.Tikito.Core.Application.Features.Users;

namespace Nebi.AccessManagement.Tikito.Core.Application.Abstractions;

/// <summary>
/// Reads what a user has configured in Tikito, and what of it currently works.
/// </summary>
/// <remarks>
/// <para>
/// Both questions are answered by the Authorization engine, because the second one is an
/// authorization question: which context conditions hold, in which order, with which reason code,
/// and whether a scope-bearing key has a reach configured on an assignment that carries it.
/// Answering it here would be a second implementation of the policy the engine already owns, and
/// the two would drift.
/// </para>
/// <para>
/// A port owned by Tikito; the adapter in Tikito.Infrastructure calls the engine in process.
/// The engine is <b>not</b> asked whether the administrator may look. That is this module's own
/// question and <see cref="AccessContextGuard"/> answers it first.
/// </para>
/// </remarks>
public interface IEffectiveAccessReader
{
    /// <summary>
    /// The configured and effective permissions of one user in one organization and product,
    /// resolved from a single configuration snapshot.
    /// </summary>
    UserAccessResponse Read(string userId, string organizationId, string productId);
}
