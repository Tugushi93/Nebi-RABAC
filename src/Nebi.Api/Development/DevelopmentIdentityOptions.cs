namespace Nebi.Api.Development;

/// <summary>
/// Switches the Development Identity module on, and sets the lifetime of the tokens it issues.
/// </summary>
/// <remarks>
/// <para>
/// The module is off unless it is turned on here. The Development environment alone is not
/// enough: an environment name is inherited from whatever launched the process, so a host started
/// with <c>ASPNETCORE_ENVIRONMENT=Development</c> by accident would otherwise expose a token
/// endpoint nobody asked for. Requiring an explicit flag means the surface exists only where
/// someone wrote it down.
/// </para>
/// <para>
/// Startup fails if the flag is set outside Development, for the same reason startup fails on a
/// development signing key found there: a configuration file that travels further than it was
/// meant to should stop the process rather than quietly widen it.
/// </para>
/// </remarks>
public sealed class DevelopmentIdentityOptions
{
    public const string SectionName = "DevelopmentIdentity";

    /// <summary>
    /// Maps <c>GET /dev/users</c> and <c>POST /dev/token</c>. Off by default, and permitted only
    /// in the Development environment.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>Lifetime of an issued token. Short enough that a copied token stops working.</summary>
    public int TokenLifetimeMinutes { get; set; } = 60;
}
