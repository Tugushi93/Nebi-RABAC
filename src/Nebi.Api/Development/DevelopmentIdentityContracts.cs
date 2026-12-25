using System.Text.Json.Serialization;

namespace Nebi.Api.Development;

/// <summary>
/// What a caller selects: who they are, and the business context the session is for.
/// </summary>
/// <remarks>
/// <para>
/// This is the shape the centralized SSO will eventually hand us, simulated for development: an
/// authenticated user who has chosen an organization and an application. All three are required.
/// Claims, roles, permissions, groups, assignments and scope configuration are never accepted
/// here and never go into the token; authorization reads them from the current configuration on
/// every request, which is what lets a permission change take effect without a new token.
/// </para>
/// <para>
/// The selection is validated against the access configuration before a token is minted: the
/// user must exist and be active, the organization must exist with an active membership, and
/// the product must exist, be active and be enabled for the organization. The administrative
/// application (<c>access-management</c>) is not a subscribed product and needs only the active
/// membership — or platform authority, which belongs to no organization.
/// </para>
/// </remarks>
public sealed class DevelopmentTokenRequest
{
    /// <example>user-giorgi</example>
    [JsonPropertyName("userId")]
    public string? UserId { get; init; }

    /// <summary>The organization the session acts in. Omitted only by a Platform Administrator.</summary>
    /// <example>org-a</example>
    [JsonPropertyName("organizationId")]
    public string? OrganizationId { get; init; }

    /// <summary>A business product (<c>hr</c>, <c>tikito</c>, <c>chat</c>, <c>crm</c>) or <c>access-management</c>.</summary>
    /// <example>hr</example>
    [JsonPropertyName("productId")]
    public string? ProductId { get; init; }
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

    /// <summary>The <c>sub</c> claim.</summary>
    [JsonPropertyName("userId")]
    public required string UserId { get; init; }

    /// <summary>The <c>org</c> claim; absent for a Platform Administrator who selected no organization.</summary>
    [JsonPropertyName("organizationId")]
    public string? OrganizationId { get; init; }

    /// <summary>The <c>productId</c> claim.</summary>
    [JsonPropertyName("productId")]
    public required string ProductId { get; init; }
}

/// <summary>One seeded user, as the access configuration holds them.</summary>
public sealed class DevelopmentUserResponse
{
    [JsonPropertyName("userId")]
    public required string UserId { get; init; }

    [JsonPropertyName("displayName")]
    public required string DisplayName { get; init; }

    /// <summary>Active or Disabled. A disabled user gets no token and is refused by every decision.</summary>
    [JsonPropertyName("status")]
    public required string Status { get; init; }

    /// <summary>True for the development Platform Administrator, who may request a token with no organization.</summary>
    [JsonPropertyName("platformAdministrator")]
    public required bool PlatformAdministrator { get; init; }

    [JsonPropertyName("organizations")]
    public required IReadOnlyList<DevelopmentMembershipResponse> Organizations { get; init; }
}

/// <summary>
/// One membership, with the contexts a token may be requested for in it.
/// </summary>
/// <remarks>
/// Both statuses are shown because they fail differently: a disabled membership is refused at
/// token issuance, while a membership of a disabled organization is issued and then refused by
/// every decision.
/// </remarks>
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

    /// <summary>True when a token can be issued for this user in this organization.</summary>
    [JsonPropertyName("eligibleForToken")]
    public required bool EligibleForToken { get; init; }

    /// <summary>
    /// The <c>productId</c> values a token may name here: <c>access-management</c> and every
    /// active business product enabled for the organization.
    /// </summary>
    [JsonPropertyName("products")]
    public required IReadOnlyList<string> Products { get; init; }
}
