using System.Security.Claims;
using Microsoft.Extensions.Options;
using Nebi.Authorization.Configuration;

namespace Nebi.Authorization.Common.Identity;

/// <summary>
/// Extracts the Nebi user identifier from the authenticated principal.
/// </summary>
public interface IUserIdentityResolver
{
    bool TryResolveUserId(ClaimsPrincipal principal, out string userId);
}

/// <inheritdoc />
/// <remarks>
/// The identifier comes only from claims on a principal the host authenticated. No header, no
/// query value and no request body can contribute to it.
/// </remarks>
public sealed class UserIdentityResolver : IUserIdentityResolver
{
    private readonly ProxyIdentityOptions _options;

    public UserIdentityResolver(IOptions<ProxyIdentityOptions> options)
    {
        _options = options.Value;
    }

    public bool TryResolveUserId(ClaimsPrincipal principal, out string userId)
    {
        ArgumentNullException.ThrowIfNull(principal);

        foreach (var claimType in _options.UserIdClaimTypes)
        {
            var value = principal.FindFirst(claimType)?.Value;
            if (!string.IsNullOrWhiteSpace(value))
            {
                userId = value.Trim();
                return true;
            }
        }

        userId = string.Empty;
        return false;
    }
}
