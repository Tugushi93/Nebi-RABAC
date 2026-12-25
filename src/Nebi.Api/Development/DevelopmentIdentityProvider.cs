using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.Api.Authentication;

namespace Nebi.Api.Development;

/// <summary>
/// Issues development tokens, and lists the identities and contexts one can be issued for.
/// </summary>
/// <remarks>
/// <para>
/// This stands in for the centralized SSO. The future identity provider will authenticate a user
/// and let them select an organization and an application; the token then says exactly that —
/// <c>sub</c>, <c>org</c>, <c>productId</c> — and nothing about access. Everything a token asserts
/// is validated against <see cref="IAccessConfigurationReader"/>: the subject is a user that
/// exists and is active, the organization is one they actively belong to, and the product is one
/// the organization has. Nothing beyond those three selections is taken from the request.
/// </para>
/// <para>
/// Authentication and authorization are separate. An active member with no permission at all is
/// issued a token like anyone else; what they may then do is decided per request from the
/// configuration, and a permission granted or revoked after issuance is in force on the next
/// request without a new token.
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

    /// <summary>Every user in the access configuration, with the contexts a token can be requested for.</summary>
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
                    PlatformAdministrator = configuration.IsPlatformAdministrator(user.UserId),
                    Organizations = Describe(configuration, membershipsByUser, user)
                })
        ];
    }

    public DevelopmentTokenResult Issue(DevelopmentTokenRequest? request)
    {
        if (string.IsNullOrWhiteSpace(_authentication.DevelopmentSigningKey))
        {
            return DevelopmentTokenResult.NoSigningKey();
        }

        var userId = request?.UserId?.Trim();
        var organizationId = request?.OrganizationId?.Trim();
        var productId = request?.ProductId?.Trim();

        if (string.IsNullOrWhiteSpace(userId))
        {
            return DevelopmentTokenResult.Invalid(
                "missing_parameter",
                "userId is required.",
                "Call GET /dev/users for the identities and contexts this application is configured with.");
        }

        if (string.IsNullOrWhiteSpace(productId))
        {
            return DevelopmentTokenResult.Invalid(
                "missing_parameter",
                "productId is required.",
                $"Name a business product or '{AccessManagementSession.ProductId}'. " +
                "Call GET /dev/users for the contexts each identity may select.");
        }

        var configuration = _reader.GetCurrent();

        // A token for a user who does not exist would be a valid token that is denied every time
        // with unknown_user, which reads as a broken gateway rather than as a typo.
        if (configuration.FindUser(userId) is not { } user)
        {
            return DevelopmentTokenResult.Invalid(
                "unknown_development_user",
                $"No user '{userId}' in the access configuration.",
                "Call GET /dev/users for the identities this application is configured with.");
        }

        // Authentication refuses a switched-off account; it does not wait for authorization to.
        if (user.Status != EntityStatus.Active)
        {
            return DevelopmentTokenResult.Invalid(
                "user_disabled",
                $"User '{userId}' is disabled.",
                "A disabled account is not issued a token. Reactivate the account in the identity system first.");
        }

        var isPlatformAdministrator = configuration.IsPlatformAdministrator(user.UserId);
        var isAdministrativeContext = string.Equals(productId, AccessManagementSession.ProductId, StringComparison.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(organizationId))
        {
            // Platform authority is the tier above the organization and belongs to none, so the
            // administrative application is the one context that may be entered without one.
            if (!(isPlatformAdministrator && isAdministrativeContext))
            {
                return DevelopmentTokenResult.Invalid(
                    "missing_parameter",
                    "organizationId is required.",
                    "Select one of the organizations the user actively belongs to. Call GET /dev/users to see them.");
            }

            organizationId = null;
        }
        else
        {
            if (configuration.FindOrganization(organizationId) is not { } organization)
            {
                return DevelopmentTokenResult.Invalid(
                    "unknown_organization",
                    $"No organization '{organizationId}' in the access configuration.",
                    "Call GET /dev/users for the organizations each identity belongs to.");
            }

            if (organization.Status != EntityStatus.Active)
            {
                return DevelopmentTokenResult.Invalid(
                    "organization_disabled",
                    $"Organization '{organizationId}' is disabled.",
                    "A session cannot be opened in a disabled organization.");
            }

            // The membership the configuration records, not the one the caller would like to
            // have. Platform authority needs none: it administers organizations it does not
            // belong to, and that is the whole point of the tier.
            if (!isPlatformAdministrator && !configuration.IsActiveMember(user.UserId, organizationId))
            {
                return DevelopmentTokenResult.Invalid(
                    "organization_not_a_member",
                    $"User '{userId}' has no active membership of organization '{organizationId}'.",
                    "Select an organization the user actively belongs to. A disabled membership does not count.");
            }

            if (!isAdministrativeContext)
            {
                var product = configuration.FindProduct(productId);

                if (product is null)
                {
                    return DevelopmentTokenResult.Invalid(
                        "unknown_product",
                        $"No product '{productId}' in the access configuration.",
                        $"Name a business product, or '{AccessManagementSession.ProductId}' for the administrative application.");
                }

                if (product.Status != EntityStatus.Active)
                {
                    return DevelopmentTokenResult.Invalid(
                        "product_inactive",
                        $"Product '{productId}' is disabled platform-wide.",
                        "A session cannot be opened in a product nobody can use.");
                }

                if (!configuration.IsProductEnabledForOrganization(organizationId, productId))
                {
                    return DevelopmentTokenResult.Invalid(
                        "product_not_enabled_for_organization",
                        $"Product '{productId}' is not enabled for organization '{organizationId}'.",
                        "A Platform Administrator enables products per organization. Call GET /dev/users for " +
                        "the products each organization has.");
                }

                productId = product.ProductId;
            }
            else
            {
                productId = AccessManagementSession.ProductId;
            }
        }

        if (isAdministrativeContext)
        {
            productId = AccessManagementSession.ProductId;
        }

        var issuedAt = DateTimeOffset.UtcNow;
        var lifetime = TimeSpan.FromMinutes(Math.Clamp(_options.TokenLifetimeMinutes, 1, 24 * 60));
        var expires = issuedAt.Add(lifetime);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.UserId),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new(JwtRegisteredClaimNames.Iat, issuedAt.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
            new(AccessManagementSession.ProductClaim, productId!)
        };

        if (organizationId is not null)
        {
            claims.Add(new Claim(AccessManagementSession.OrganizationClaim, organizationId));
        }

        var token = new JwtSecurityToken(
            issuer: _authentication.ValidIssuers.FirstOrDefault(),
            audience: _authentication.ValidAudiences.FirstOrDefault(),
            claims: claims,
            notBefore: issuedAt.UtcDateTime,
            expires: expires.UtcDateTime,
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_authentication.DevelopmentSigningKey)),
                SecurityAlgorithms.HmacSha256));

        return DevelopmentTokenResult.Issued(new DevelopmentTokenResponse
        {
            AccessToken = new JwtSecurityTokenHandler().WriteToken(token),
            TokenType = "Bearer",
            ExpiresInSeconds = (int)lifetime.TotalSeconds,
            ExpiresAtUtc = expires,
            UserId = user.UserId,
            OrganizationId = organizationId,
            ProductId = productId!
        });
    }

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
                    var eligible = user.Status == EntityStatus.Active &&
                                   organization is { Status: EntityStatus.Active } &&
                                   configuration.IsActiveMember(user.UserId, membership.OrganizationId);

                    return new DevelopmentMembershipResponse
                    {
                        OrganizationId = membership.OrganizationId,
                        Name = organization?.Name ?? membership.OrganizationId,
                        MembershipStatus = membership.Status.ToString(),
                        OrganizationStatus = organization?.Status.ToString() ?? "Unknown",
                        EligibleForToken = eligible,
                        Products = eligible ? Products(configuration, membership.OrganizationId) : []
                    };
                })
        ];
    }

    /// <summary>The administrative application, then every active business product the organization has.</summary>
    private static IReadOnlyList<string> Products(AccessConfigurationView configuration, string organizationId)
        =>
        [
            AccessManagementSession.ProductId,
            .. configuration.GetOrganizationProducts(organizationId)
                .Where(link => link.Status == EntityStatus.Active)
                .Select(link => configuration.FindProduct(link.ProductId))
                .OfType<Product>()
                .Where(product => product.Status == EntityStatus.Active)
                .Where(product => !string.Equals(product.ProductId, "access", StringComparison.OrdinalIgnoreCase))
                .Select(product => product.ProductId)
                .OrderBy(productId => productId, StringComparer.Ordinal)
        ];
}

/// <summary>The outcome of an issue request: a token, or why there is none.</summary>
internal sealed class DevelopmentTokenResult
{
    private DevelopmentTokenResult(
        DevelopmentTokenResponse? token,
        string? reasonCode,
        string? title,
        string? detail,
        bool signingKeyMissing)
    {
        Token = token;
        ReasonCode = reasonCode;
        Title = title;
        Detail = detail;
        SigningKeyMissing = signingKeyMissing;
    }

    public DevelopmentTokenResponse? Token { get; }

    public string? ReasonCode { get; }

    public string? Title { get; }

    public string? Detail { get; }

    public bool SigningKeyMissing { get; }

    public static DevelopmentTokenResult Issued(DevelopmentTokenResponse token)
        => new(token, null, null, null, false);

    public static DevelopmentTokenResult Invalid(string reasonCode, string title, string detail)
        => new(null, reasonCode, title, detail, false);

    public static DevelopmentTokenResult NoSigningKey()
        => new(
            null,
            "development_signing_key_missing",
            "No development signing key is configured.",
            "Set Authentication:DevelopmentSigningKey. Without it, no token issued here could be validated.",
            true);
}
