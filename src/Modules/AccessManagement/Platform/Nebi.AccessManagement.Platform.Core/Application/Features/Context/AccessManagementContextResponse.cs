namespace Nebi.AccessManagement.Platform.Core.Application.Features.Context;

/// <summary>
/// Everything an administrative client needs to initialise itself for one organization.
/// </summary>
/// <remarks>
/// <para>
/// One request, one consistent snapshot, no product in the token. A client renders its navigation
/// from <paramref name="Products"/> and enables or hides each administrative action from that
/// product's <see cref="ProductCapabilitiesResponse"/>, so it never has to know that HR is the
/// scoped one or that the access product is internal.
/// </para>
/// <para>
/// This is a description of what the caller may do, not permission to do it. Every management
/// endpoint re-checks the same rules for itself: a stale or tampered context changes nothing,
/// because nothing downstream trusts it.
/// </para>
/// </remarks>
/// <param name="Organization">
/// <c>null</c> only for a Platform Administrator who selected no organization. Every other
/// successful response has one.
/// </param>
/// <param name="Products">
/// The business products of this organization that are available to administer, ordered by
/// identifier so a client can render them without sorting. Empty is a valid answer.
/// </param>
/// <param name="PlatformCapabilities">
/// <c>null</c> for anyone who is not a Platform Administrator.
/// </param>
public sealed record AccessManagementContextResponse(
    ContextUserResponse User,
    AdministrationResponse Administration,
    ContextOrganizationResponse? Organization,
    IReadOnlyList<ContextProductResponse> Products,
    PlatformCapabilitiesResponse? PlatformCapabilities);

public sealed record ContextUserResponse(string UserId, string DisplayName);

/// <param name="IsOrganizationAdmin">
/// Whether the caller holds administrative authority in the resolved organization. False for a
/// Platform Administrator who selected none, and false for one whose authority here is platform
/// authority rather than an organization assignment.
/// </param>
public sealed record AdministrationResponse(bool IsPlatformAdmin, bool IsOrganizationAdmin);

public sealed record ContextOrganizationResponse(string OrganizationId, string Name, string Status);

/// <param name="AuthorizationMode">
/// What the product declares: <c>ScopedRbac</c> or <c>StandardRbac</c>. A client should branch on
/// <paramref name="SupportsScopes"/> rather than on this, and on neither rather than on the
/// product identifier.
/// </param>
/// <param name="SupportedScopeKinds">
/// The scope kinds this product's registered integration accepts, ordered. Empty for a product
/// that evaluates no scope.
/// </param>
public sealed record ContextProductResponse(
    string ProductId,
    string Name,
    string AuthorizationMode,
    bool SupportsScopes,
    IReadOnlyList<string> SupportedScopeKinds,
    ProductCapabilitiesResponse Capabilities);

/// <summary>
/// What the caller may do with this product's access configuration.
/// </summary>
/// <remarks>
/// Each flag is one administrative permission the caller actually holds, resolved by the
/// authorization engine from the same snapshot as the rest of the response. They are not a
/// convenience summary of a role name and not a function of who the caller is.
/// </remarks>
/// <param name="CanManageScopes">
/// Requires both the scope permission and a product that evaluates scope, which is why it is the
/// one capability that can differ between two products in the same organization.
/// </param>
public sealed record ProductCapabilitiesResponse(
    bool CanViewDirectory,
    bool CanManageGroups,
    bool CanManageRoles,
    bool CanManagePermissions,
    bool CanManageAssignments,
    bool CanManageScopes,
    bool CanViewAudit);

/// <summary>What a Platform Administrator may do above the organization tier.</summary>
public sealed record PlatformCapabilitiesResponse(
    bool CanManageOrganizations,
    bool CanManageOrganizationProducts,
    bool CanManageOrganizationAdministrators);
