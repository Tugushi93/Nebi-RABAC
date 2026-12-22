using Nebi.Authorization.Proxy.Routing;
namespace Nebi.Authorization.Features.Decide;

/// <summary>
/// The immutable input to an authorization decision.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="UserId"/> always originates from the authenticated identity, never from a request
/// header or body. <see cref="OrganizationId"/> is the organization the request is evaluated in;
/// it is checked against the authenticated principal's membership claims before this context is
/// built, and it is re-checked by the central Authorization Service, which is the authority on
/// membership.
/// </para>
/// <para>
/// A handler refines the context with <c>with</c> expressions, so every stage of the pipeline
/// observes a value that cannot be mutated behind its back.
/// </para>
/// </remarks>
public sealed record AuthorizationContext
{
    /// <summary>The authenticated subject, taken from the identity token.</summary>
    public required string UserId { get; init; }

    /// <summary>The product the matched route belongs to, from trusted server-side route metadata.</summary>
    public required string ProductId { get; init; }

    /// <summary>The organization the request is evaluated in.</summary>
    public required string OrganizationId { get; init; }

    /// <summary>The stable permission key declared by the product for this endpoint.</summary>
    public required string PermissionKey { get; init; }

    /// <summary>The scope dimension to evaluate, or <see cref="ScopeRequirement.None"/>.</summary>
    public ScopeRequirement ScopeRequirement { get; init; } = ScopeRequirement.None;

    /// <summary>The kind of resource acted on, when the permission is scope-bearing.</summary>
    public string? ResourceType { get; init; }

    /// <summary>The identifier of the resource acted on, when the permission is scope-bearing.</summary>
    public string? ResourceId { get; init; }

    /// <summary>Correlates the decision with the proxy request, the product request and the audit trail.</summary>
    public required string CorrelationId { get; init; }
}
