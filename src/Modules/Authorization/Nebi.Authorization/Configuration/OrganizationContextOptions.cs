namespace Nebi.Authorization.Configuration;

/// <summary>
/// How the organization a request is evaluated in is determined.
/// </summary>
/// <remarks>
/// The inbound selection header must be a different name from the forwarded identity header:
/// the forwarded one is stripped from every incoming request, so reusing it would silently
/// discard the selection. Startup validation refuses a configuration where the two collide.
/// /// A client may <em>select</em> an active organization, but selection is never proof of
/// membership. The selected value must appear in the authenticated principal membership claims,
/// and the central Authorization Service checks membership again when it evaluates assignments.
/// </remarks>
public sealed class OrganizationContextOptions
{
    /// <summary>Header a client uses to select the active organization among those it belongs to.</summary>
    public string HeaderName { get; set; } = "X-Nebi-Active-Organization";

    /// <summary>
    /// Claim types listing the organizations the authenticated principal belongs to. These claims
    /// are the only accepted evidence of membership at the proxy.
    /// </summary>
    public List<string> MembershipClaimTypes { get; set; } = [];

    /// <summary>
    /// When false the header is ignored entirely and the organization must be unambiguous in the
    /// token. Useful for products that are single-organization by construction.
    /// </summary>
    public bool AllowHeaderSelection { get; set; } = true;

    /// <summary>
    /// When true and the principal belongs to exactly one organization, that organization is used
    /// if the client selected none. With several memberships and no selection the request is
    /// rejected as ambiguous rather than resolved by guessing.
    /// </summary>
    public bool InferSingleMembership { get; set; } = true;
}

/// <summary>
/// Fails startup when organization membership could not be established from any claim.
/// </summary>
public sealed class OrganizationContextOptionsValidator : Microsoft.Extensions.Options.IValidateOptions<OrganizationContextOptions>
{
    public Microsoft.Extensions.Options.ValidateOptionsResult Validate(string? name, OrganizationContextOptions options)
    {
        var errors = new List<string>();

        if (options.MembershipClaimTypes.Count == 0)
        {
            errors.Add(
                "OrganizationContext: at least one entry in MembershipClaimTypes is required. " +
                "Without it no organization could ever be proved, so every protected request would be rejected.");
        }

        if (options.AllowHeaderSelection && string.IsNullOrWhiteSpace(options.HeaderName))
        {
            errors.Add("OrganizationContext: HeaderName is required when AllowHeaderSelection is enabled.");
        }

        return errors.Count == 0
            ? Microsoft.Extensions.Options.ValidateOptionsResult.Success
            : Microsoft.Extensions.Options.ValidateOptionsResult.Fail(errors);
    }
}
