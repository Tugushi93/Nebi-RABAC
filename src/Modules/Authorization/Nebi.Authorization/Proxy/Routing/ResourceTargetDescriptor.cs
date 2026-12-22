namespace Nebi.Authorization.Proxy.Routing;

/// <summary>
/// Declares where the resource acted on by a scope-bearing endpoint can be found.
/// </summary>
public sealed record ResourceTargetDescriptor
{
    /// <summary>The kind of resource, for example <c>Person</c> or <c>Brand</c>.</summary>
    public required string ResourceType { get; init; }

    /// <summary>The source the identifier is read from. Phase 1: <see cref="ResourceTargetSource.Route"/>.</summary>
    public required ResourceTargetSource Source { get; init; }

    /// <summary>
    /// The route parameter name holding the identifier, for example <c>employeeId</c> in
    /// <c>/employees/{employeeId}/vacations/{vacationId}/approve</c>.
    /// </summary>
    public required string Key { get; init; }
}
