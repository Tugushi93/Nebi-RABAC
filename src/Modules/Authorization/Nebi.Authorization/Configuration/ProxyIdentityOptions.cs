namespace Nebi.Authorization.Configuration;

/// <summary>
/// How the proxy reads the caller identity out of an already-authenticated principal.
/// </summary>
/// <remarks>
/// The proxy does not authenticate anyone. The host owns the authentication scheme, validates the
/// token and establishes the principal; the proxy only needs to know which claim carries the
/// Nebi user identifier. Keeping it to that means the proxy module has no opinion about token
/// formats, issuers or signing keys, and the single application has exactly one place where
/// those are configured.
/// </remarks>
public sealed class ProxyIdentityOptions
{
    public const string SectionName = "ProxyIdentity";

    /// <summary>
    /// Claim types searched, in order, for the user identifier. The first one present wins.
    /// </summary>
    public List<string> UserIdClaimTypes { get; set; } = ["sub"];
}
