using Nebi.AccessManagement.MockData.Application;

namespace Nebi.AccessManagement.Platform.Core.Application.Abstractions;

/// <summary>
/// Decides whether an actor may perform an administrative operation.
/// </summary>
/// <remarks>
/// <para>
/// The Access Management API is itself protected by the access model it manages: an administrator
/// is a user holding an <c>access.*</c> permission through an ordinary group, role and assignment
/// in the <c>access</c> product. There is no Super Admin bypass and no "authenticated means
/// administrator" shortcut.
/// </para>
/// <para>
/// A port owned by the module that needs it. The implementation, in this module's Infrastructure,
/// calls the Authorization engine in process; it must never go out through a gateway that is
/// itself configured by this module.
/// </para>
/// </remarks>
public interface IAdministrativeAuthorizer
{
    /// <summary>Checks one administrative permission in the organization the change targets.</summary>
    OperationResult Authorize(AdministrativeAction action);
}

/// <param name="TargetProductId">
/// The product whose configuration is being read or changed. Recorded for the audit trail;
/// per-product delegation of administrative rights is not implemented in this phase.
/// </param>
public sealed record AdministrativeAction(
    string ActorId,
    string OrganizationId,
    string TargetProductId,
    string PermissionKey);
