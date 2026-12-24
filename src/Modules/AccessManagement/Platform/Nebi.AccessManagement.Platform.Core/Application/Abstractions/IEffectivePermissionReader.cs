namespace Nebi.AccessManagement.Platform.Core.Application.Abstractions;

/// <summary>
/// Reads the permission keys a user can actually use right now in one product and organization.
/// </summary>
/// <remarks>
/// <para>
/// The platform asks this one question, to decide which administrative capabilities to offer in
/// the context response. The answer is the engine's: which context conditions hold, in which
/// order, with which reason, is policy the Authorization module already owns, and a second
/// implementation here would be a second engine.
/// </para>
/// <para>
/// Deliberately narrower than the per-product user-access read. The platform needs the effective
/// set and nothing else, so that is all this port says.
/// </para>
/// </remarks>
public interface IEffectivePermissionReader
{
    IReadOnlyList<string> ReadEffectivePermissionKeys(string userId, string organizationId, string productId);
}
