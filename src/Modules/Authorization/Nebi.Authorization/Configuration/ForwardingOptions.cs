namespace Nebi.Authorization.Configuration;

/// <summary>
/// The forwarding trust boundary: which inbound headers are stripped, and which identity headers
/// the proxy adds after a request has been authorized.
/// </summary>
public sealed class ForwardingOptions
{
    /// <summary>
    /// Inbound headers removed from every request before any middleware reads it. These carry
    /// identity meaning downstream, so a client must not be able to supply them.
    /// </summary>
    public List<string> UntrustedInboundHeaders { get; set; } =
    [
        "X-Nebi-User-Id",
        "X-Nebi-Organization-Id",
        "X-Nebi-Product-Id",
        "X-Nebi-Permission-Key",
        "X-Nebi-Authorization-Mode",
        "X-Nebi-Resource-Type",
        "X-Nebi-Resource-Id"
    ];

    /// <summary>
    /// When true the proxy adds the decided identity and authorization context as headers on the
    /// forwarded request. Products must treat these as advisory context from a trusted peer, not
    /// as an authorization result on their own; see the trust boundary section of the README.
    /// </summary>
    public bool AddIdentityHeaders { get; set; } = true;

    /// <summary>
    /// Route identifiers explicitly approved for anonymous forwarding.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A route carrying <c>Nebi.Protected: "false"</c> is forwarded without authentication or an
    /// authorization decision. That is a deliberate hole in the gate, and route metadata alone is
    /// too quiet a place to open one: a single edited string in a large routing file turns a
    /// business endpoint public, and nothing about the diff looks like a security change.
    /// </para>
    /// <para>
    /// Requiring the route identifier to appear here as well means opening a route to anonymous
    /// traffic takes two deliberate edits in two files, and the approved set can be read in one
    /// place during review. Startup validation refuses any public route not listed here, and
    /// refuses an entry here that no longer names a public route, so the list cannot rot into a
    /// standing approval for something that changed underneath it.
    /// </para>
    /// </remarks>
    public List<string> ApprovedPublicRoutes { get; set; } = [];
}
