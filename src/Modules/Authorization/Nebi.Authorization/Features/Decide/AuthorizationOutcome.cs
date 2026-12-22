namespace Nebi.Authorization.Features.Decide;

/// <summary>
/// The three explicit outcomes of an authorization evaluation. There is no implicit
/// fourth state: anything that is not <see cref="Allowed"/> stops the request.
/// </summary>
public enum AuthorizationOutcome
{
    /// <summary>The request may be forwarded to the destination product.</summary>
    Allowed = 1,

    /// <summary>The caller is known but is not permitted to perform the operation. Maps to HTTP 403.</summary>
    Denied = 2,

    /// <summary>
    /// No decision could be obtained (the Authorization Service failed, timed out or answered
    /// unexpectedly). Fail closed: maps to HTTP 503 and is never treated as allowed.
    /// </summary>
    Unavailable = 3
}
