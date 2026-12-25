using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nebi.Authorization.Common;
using Nebi.Authorization.Configuration;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.Features.GetEffectivePermissions;
using Nebi.Authorization.Features.ResolveScope;

namespace Nebi.Authorization;

/// <summary>
/// Everything the module publishes to a host: what to register, and what to map.
/// </summary>
/// <remarks>
/// The module is a decision service and nothing else. It answers <c>POST /authz/decide</c> for
/// one target and <c>POST /authz/resolve-scope</c> for a collection; it does not route, forward,
/// or inspect a product request. Each product runs its own gateway and calls this over HTTP.
/// </remarks>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the evaluation engine: the decision use cases and the facade in front of them.
    /// </summary>
    public static IServiceCollection AddNebiAuthorizationCore(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<DecideHandler>();
        services.AddScoped<GetEffectivePermissionsHandler>();
        services.AddScoped<ResolveScopeHandler>();
        services.AddScoped<IAuthorizationDecisionService, AuthorizationDecisionService>();

        return services;
    }

    /// <summary>
    /// Registers what the decision endpoint needs around the engine: its service-token options
    /// and the correlation identifier.
    /// </summary>
    public static IServiceCollection AddNebiAuthorization(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.Configure<ObservabilityOptions>(configuration.GetSection(ConfigurationSections.Observability));

        return services;
    }

    /// <summary>
    /// Establishes the correlation identifier for every request the host serves.
    /// </summary>
    /// <remarks>
    /// Registered at application level rather than inside a branch, so the decision endpoint, the
    /// Access Management API and the development endpoints all carry one.
    /// </remarks>
    public static WebApplication UseNebiCorrelationId(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseMiddleware<CorrelationIdMiddleware>();

        return app;
    }
}

/// <summary>
/// The facade behind <see cref="IAuthorizationDecisionService"/>. It routes to the use case that
/// owns each capability and holds no logic of its own.
/// </summary>
internal sealed class AuthorizationDecisionService : IAuthorizationDecisionService
{
    private readonly DecideHandler _decide;
    private readonly GetEffectivePermissionsHandler _effectivePermissions;
    private readonly ResolveScopeHandler _resolveScope;

    public AuthorizationDecisionService(
        DecideHandler decide,
        GetEffectivePermissionsHandler effectivePermissions,
        ResolveScopeHandler resolveScope)
    {
        _decide = decide;
        _effectivePermissions = effectivePermissions;
        _resolveScope = resolveScope;
    }

    public AuthorizationDecisionResult Decide(AuthorizationDecisionInput input) => _decide.Handle(input);

    public EffectivePermissionsResult GetEffectivePermissions(EffectivePermissionsInput input)
        => _effectivePermissions.Handle(input);

    public ScopeResolutionResult ResolveScope(ScopeResolutionInput input) => _resolveScope.Handle(input);
}
