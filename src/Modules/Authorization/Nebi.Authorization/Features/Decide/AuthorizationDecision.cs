using Nebi.Authorization.Common.Errors;
namespace Nebi.Authorization.Features.Decide;

/// <summary>
/// The immutable outcome of an authorization evaluation.
/// </summary>
public sealed record AuthorizationDecision
{
    private AuthorizationDecision(AuthorizationOutcome outcome, string reasonCode, string correlationId)
    {
        Outcome = outcome;
        ReasonCode = reasonCode;
        CorrelationId = correlationId;
    }

    public AuthorizationOutcome Outcome { get; }

    /// <summary>A stable code from <see cref="ReasonCodes"/> explaining the outcome.</summary>
    public string ReasonCode { get; }

    public string CorrelationId { get; }

    /// <summary>True only for <see cref="AuthorizationOutcome.Allowed"/>. Deny is the default everywhere else.</summary>
    public bool IsAllowed => Outcome == AuthorizationOutcome.Allowed;

    public static AuthorizationDecision Allow(string correlationId, string reasonCode = ReasonCodes.Allowed)
        => new(AuthorizationOutcome.Allowed, reasonCode, correlationId);

    public static AuthorizationDecision Deny(string correlationId, string reasonCode)
        => new(AuthorizationOutcome.Denied, reasonCode, correlationId);

    public static AuthorizationDecision Unavailable(string correlationId, string reasonCode)
        => new(AuthorizationOutcome.Unavailable, reasonCode, correlationId);
}
