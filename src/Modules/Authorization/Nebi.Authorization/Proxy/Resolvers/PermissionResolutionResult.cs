using Nebi.Authorization.Proxy.Routing;
namespace Nebi.Authorization.Proxy.Resolvers;

/// <summary>
/// The result of permission resolution. A failure carries the reason code used for the error
/// response. There is no "unknown permission, forward anyway" case.
/// </summary>
public sealed record PermissionResolutionResult
{
    private PermissionResolutionResult(PermissionMatch? match, string? reasonCode)
    {
        Match = match;
        ReasonCode = reasonCode;
    }

    public PermissionMatch? Match { get; }

    public string? ReasonCode { get; }

    public bool Succeeded => Match is not null;

    public static PermissionResolutionResult Resolved(PermissionMatch match) => new(match, null);

    public static PermissionResolutionResult Failed(string reasonCode) => new(null, reasonCode);
}
