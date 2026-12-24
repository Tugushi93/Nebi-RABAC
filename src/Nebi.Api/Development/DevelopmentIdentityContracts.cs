using System.Text.Json.Serialization;

namespace Nebi.Api.Development;

/// <summary>
/// The only thing a caller may say: which seeded user to issue a token for.
/// </summary>
/// <remarks>
/// There is deliberately nothing else on this type. Claims, roles, permissions and organization
/// memberships are read from the access configuration, never accepted from the request. A token
/// endpoint that minted whatever it was handed would not be a development convenience, it would be
/// a way to assert any identity in any organization, and every test run through it would prove
/// nothing about the authorization rules.
/// </remarks>
public sealed class DevelopmentTokenRequest
{
    /// <example>user-nino</example>
    [JsonPropertyName("userId")]
    public string? UserId { get; init; }
}

public sealed class DevelopmentTokenResponse
{
    /// <summary>The signed JWT. Send it as <c>Authorization: Bearer {accessToken}</c>.</summary>
    [JsonPropertyName("accessToken")]
    public required string AccessToken { get; init; }

    /// <example>Bearer</example>
    [JsonPropertyName("tokenType")]
    public required string TokenType { get; init; }

    [JsonPropertyName("expiresInSeconds")]
    public required int ExpiresInSeconds { get; init; }

    [JsonPropertyName("expiresAtUtc")]
    public required DateTimeOffset ExpiresAtUtc { get; init; }

    /// <summary>
    /// The organizations the token asserts, taken from the user's active memberships. Shown so a
    /// caller knows which value <c>X-Nebi-Active-Organization</c> will accept; it is not an input.
    /// </summary>
    [JsonPropertyName("organizations")]
    public required IReadOnlyList<string> Organizations { get; init; }
}

/// <summary>One seeded user, as the access configuration holds them.</summary>
public sealed class DevelopmentUserResponse
{
    [JsonPropertyName("userId")]
    public required string UserId { get; init; }

    [JsonPropertyName("displayName")]
    public required string DisplayName { get; init; }

    /// <summary>Active or Disabled. A disabled user is refused before any assignment is considered.</summary>
    [JsonPropertyName("status")]
    public required string Status { get; init; }

    [JsonPropertyName("organizations")]
    public required IReadOnlyList<DevelopmentMembershipResponse> Organizations { get; init; }
}

/// <summary>
/// One membership. Both statuses are shown because they fail differently: a disabled membership
/// is not asserted by the token at all, while a membership of a disabled organization is asserted
/// and then refused by the decision.
/// </summary>
public sealed class DevelopmentMembershipResponse
{
    [JsonPropertyName("organizationId")]
    public required string OrganizationId { get; init; }

    [JsonPropertyName("name")]
    public required string Name { get; init; }

    [JsonPropertyName("membershipStatus")]
    public required string MembershipStatus { get; init; }

    [JsonPropertyName("organizationStatus")]
    public required string OrganizationStatus { get; init; }

    /// <summary>True when a token issued for this user carries this organization.</summary>
    [JsonPropertyName("assertedByToken")]
    public required bool AssertedByToken { get; init; }
}
