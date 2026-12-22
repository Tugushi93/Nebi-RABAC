using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Configuration;

namespace Nebi.Authorization.Common.Identity;

/// <summary>
/// Determines the organization a request is evaluated in.
/// </summary>
public interface IOrganizationContextResolver
{
    OrganizationResolutionResult Resolve(HttpContext context, ClaimsPrincipal principal);
}

/// <summary>
/// The outcome of organization resolution.
/// </summary>
public sealed record OrganizationResolutionResult
{
    private OrganizationResolutionResult(string? organizationId, string? reasonCode)
    {
        OrganizationId = organizationId;
        ReasonCode = reasonCode;
    }

    public string? OrganizationId { get; }

    public string? ReasonCode { get; }

    public bool Succeeded => OrganizationId is not null;

    public static OrganizationResolutionResult Resolved(string organizationId) => new(organizationId, null);

    public static OrganizationResolutionResult Failed(string reasonCode) => new(null, reasonCode);
}

/// <inheritdoc cref="IOrganizationContextResolver" />
/// <remarks>
/// A client may select which of its organizations a request runs in, but selection is never
/// treated as proof. The selected value must appear in the membership claims of the authenticated
/// token, which is evidence issued by the identity provider rather than supplied by the caller.
/// The central Authorization Service checks organization membership again when it evaluates
/// assignments, so the proxy check is an early, cheap rejection, not the authority.
/// </remarks>
public sealed class OrganizationContextResolver : IOrganizationContextResolver
{
    private readonly OrganizationContextOptions _options;

    public OrganizationContextResolver(IOptions<OrganizationContextOptions> options)
    {
        _options = options.Value;
    }

    public OrganizationResolutionResult Resolve(HttpContext context, ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(principal);

        var memberships = GetMemberships(principal);
        var requested = GetRequestedOrganization(context);

        if (requested is not null)
        {
            if (!memberships.Contains(requested))
            {
                // The caller asked for an organization the token does not vouch for. This is a
                // refusal, not a hint to fall back to another organization.
                return OrganizationResolutionResult.Failed(ReasonCodes.OrganizationNotAMember);
            }

            return OrganizationResolutionResult.Resolved(requested);
        }

        if (memberships.Count == 0)
        {
            return OrganizationResolutionResult.Failed(ReasonCodes.OrganizationRequired);
        }

        if (memberships.Count == 1 && _options.InferSingleMembership)
        {
            return OrganizationResolutionResult.Resolved(memberships.First());
        }

        // Several memberships and no selection: the request is ambiguous. Picking one would be a
        // guess about which organization the caller meant to act in.
        return OrganizationResolutionResult.Failed(
            memberships.Count > 1 ? ReasonCodes.OrganizationAmbiguous : ReasonCodes.OrganizationRequired);
    }

    private string? GetRequestedOrganization(HttpContext context)
    {
        if (!_options.AllowHeaderSelection || string.IsNullOrWhiteSpace(_options.HeaderName))
        {
            return null;
        }

        var values = context.Request.Headers[_options.HeaderName];
        if (values.Count != 1)
        {
            return null;
        }

        var value = values[0];
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private HashSet<string> GetMemberships(ClaimsPrincipal principal)
    {
        var memberships = new HashSet<string>(StringComparer.Ordinal);

        foreach (var claimType in _options.MembershipClaimTypes)
        {
            foreach (var claim in principal.FindAll(claimType))
            {
                if (!string.IsNullOrWhiteSpace(claim.Value))
                {
                    memberships.Add(claim.Value.Trim());
                }
            }
        }

        return memberships;
    }
}
