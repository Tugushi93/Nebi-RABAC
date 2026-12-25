namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Permissions;

/// <param name="TargetDimension">
/// None, Person or Brand. It decides whether a decision for this key evaluates a target, and it
/// must agree with the ScopeRequirement the proxy manifest declares for the same key.
/// </param>
public sealed record PermissionResponse(
    string PermissionKey,
    string ProductId,
    string TargetDimension,
    string Status);
