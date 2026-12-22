using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.PublicContracts;
using Nebi.Api.Authentication;

namespace Nebi.Api.Development;

/// <summary>
/// Issues development tokens, and lists the identities one can be issued for.
/// </summary>
/// <remarks>
/// <para>
/// Everything a token asserts comes from <see cref="IAccessConfigurationReader"/>: the subject is
/// a user that exists in the configuration, and the organization claims are that user's active
/// memberships as the configuration records them. Nothing is taken from the request beyond the
/// user identifier, and no identity is kept here — there is no second copy of the seeded users,
/// so this cannot describe an identity the authorization engine would not recognise.
/// </para>
/// <para>
/// This is not an authentication bypass. The result is an ordinary signed JWT whose issuer,
/// audience, lifetime and signature are validated by the same handler, with the same parameters,
/// as a token from the identity provider. Only the key differs, and that key exists only in
/// Development.
/// </para>
/// </remarks>
internal sealed class DevelopmentIdentityProvider
{
    private readonly IAccessConfigurationReader _reader;
    private readonly NebiAuthenticationOptions _authentication;
    private readonly DevelopmentIdentityOptions _options;

    public DevelopmentIdentityProvider(
        IAccessConfigurationReader reader,
        IOptions<NebiAuthenticationOptions> authentication,
        IOptions<DevelopmentIdentityOptions> options)
    {
        _reader = reader;
        _authentication = authentication.Value;
        _options = options.Value;
    }

    /// <summary>Every user in the access configuration, with the memberships it records for them.</summary>
    public IReadOnlyList<DevelopmentUserResponse> ListUsers()
    {
        var configuration = _reader.GetCurrent();

        var membershipsByUser = configuration.Tables.OrganizationMemberships
            .GroupBy(membership => membership.UserId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.OrdinalIgnoreCase);

        return
        [
            .. configuration.Users
                .OrderBy(user => user.UserId, StringComparer.Ordinal)
                .Select(user => new DevelopmentUserResponse
                {
                    UserId = user.UserId,
                    DisplayName = user.DisplayName,
                    Status = user.Status.ToString(),
                    Organizations = Describe(configuration, membershipsByUser, user)
                })
        ];
    }

    public DevelopmentTokenResult Issue(string? userId)
    {
        if (string.IsNullOrWhiteSpace(_authentication.DevelopmentSigningKey))
        {
            return DevelopmentTokenResult.NoSigningKey();
        }

        if (string.IsNullOrWhiteSpace(userId))
        {
            return DevelopmentTokenResult.Invalid(
                "userId is required.",
                "Call GET /dev/users for the identities this application is configured with.");
        }

        var configuration = _reader.GetCurrent();

        // A token for a user who does not exist would be a valid token that is denied every time
        // with unknown_user, which reads as a broken gateway rather than as a typo.
        if (configuration.FindUser(userId) is not { } user)
        {
            return DevelopmentTokenResult.Invalid(
                $"No user '{userId}' in the access configuration.",
                "Call GET /dev/users for the identities this application is configured with.");
        }

        // The memberships the configuration records, not the ones the caller would like to have.
        // A disabled membership is left out entirely: it is not an organization this user may act
        // in, so the token must not assert it.
        var organizations = ActiveMemberships(configuration, user.UserId);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.UserId),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };

        claims.AddRange(organizations.Select(organizationId => new Claim("org", organizationId)));

        var lifetime = TimeSpan.FromMinutes(Math.Clamp(_options.TokenLifetimeMinutes, 1, 24 * 60));
        var issuedAt = DateTime.UtcNow;
        var expires = issuedAt.Add(lifetime);

        var token = new JwtSecurityToken(
            issuer: _authentication.ValidIssuers.FirstOrDefault(),
            audience: _authentication.ValidAudiences.FirstOrDefault(),
            claims: claims,
            notBefore: issuedAt,
            expires: expires,
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_authentication.DevelopmentSigningKey)),
                SecurityAlgorithms.HmacSha256));

        return DevelopmentTokenResult.Issued(new DevelopmentTokenResponse
        {
            AccessToken = new JwtSecurityTokenHandler().WriteToken(token),
            TokenType = "Bearer",
            ExpiresInSeconds = (int)lifetime.TotalSeconds,
            ExpiresAtUtc = new DateTimeOffset(expires, TimeSpan.Zero),
            Organizations = organizations
        });
    }

    private static IReadOnlyList<string> ActiveMemberships(AccessConfigurationView configuration, string userId)
        =>
        [
            .. configuration.Tables.OrganizationMemberships
                .Where(membership =>
                    string.Equals(membership.UserId, userId, StringComparison.OrdinalIgnoreCase) &&
                    configuration.IsActiveMember(userId, membership.OrganizationId))
                .Select(membership => membership.OrganizationId)
                .OrderBy(organizationId => organizationId, StringComparer.Ordinal)
        ];

    private static IReadOnlyList<DevelopmentMembershipResponse> Describe(
        AccessConfigurationView configuration,
        IReadOnlyDictionary<string, OrganizationMembership[]> membershipsByUser,
        User user)
    {
        if (!membershipsByUser.TryGetValue(user.UserId, out var memberships))
        {
            return [];
        }

        return
        [
            .. memberships
                .OrderBy(membership => membership.OrganizationId, StringComparer.Ordinal)
                .Select(membership =>
                {
                    var organization = configuration.FindOrganization(membership.OrganizationId);

                    return new DevelopmentMembershipResponse
                    {
                        OrganizationId = membership.OrganizationId,
                        Name = organization?.Name ?? membership.OrganizationId,
                        MembershipStatus = membership.Status.ToString(),
                        OrganizationStatus = organization?.Status.ToString() ?? "Unknown",
                        AssertedByToken = configuration.IsActiveMember(user.UserId, membership.OrganizationId)
                    };
                })
        ];
    }
}

/// <summary>The outcome of an issue request: a token, or why there is none.</summary>
internal sealed class DevelopmentTokenResult
{
    private DevelopmentTokenResult(
        DevelopmentTokenResponse? token,
        string? title,
        string? detail,
        bool signingKeyMissing)
    {
        Token = token;
        Title = title;
        Detail = detail;
        SigningKeyMissing = signingKeyMissing;
    }

    public DevelopmentTokenResponse? Token { get; }

    public string? Title { get; }

    public string? Detail { get; }

    public bool SigningKeyMissing { get; }

    public static DevelopmentTokenResult Issued(DevelopmentTokenResponse token)
        => new(token, null, null, false);

    public static DevelopmentTokenResult Invalid(string title, string detail)
        => new(null, title, detail, false);

    public static DevelopmentTokenResult NoSigningKey()
        => new(
            null,
            "No development signing key is configured.",
            "Set Authentication:DevelopmentSigningKey. Without it, no token issued here could be validated.",
            true);
}
