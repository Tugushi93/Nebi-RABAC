namespace Nebi.Authorization.Common.Errors;

/// <summary>
/// Stable, machine-readable reason codes. They are returned to callers in the error contract,
/// logged, and used as a (low-cardinality) metric dimension, so they must stay stable.
/// </summary>
public static class ReasonCodes
{
    // ---- allowed -------------------------------------------------------------------------
    public const string Allowed = "allowed";

    // ---- identity (401) ------------------------------------------------------------------
    public const string Unauthenticated = "unauthenticated";
    public const string UserIdentifierMissing = "user_identifier_missing";

    // ---- routing and product resolution (404) --------------------------------------------
    public const string RouteNotFound = "route_not_found";
    public const string RouteMetadataMissing = "route_metadata_missing";
    public const string ProductUnknown = "product_unknown";
    public const string ProductDisabled = "product_disabled";

    // ---- organization context ------------------------------------------------------------
    public const string OrganizationRequired = "organization_required";          // 400
    public const string OrganizationAmbiguous = "organization_ambiguous";        // 400
    public const string OrganizationNotAMember = "organization_not_a_member";    // 403

    // ---- permission resolution (403) -------------------------------------------------------
    public const string PermissionManifestMissing = "permission_manifest_missing";
    public const string PermissionMetadataMissing = "permission_metadata_missing";

    // ---- scope / resource target -----------------------------------------------------------
    public const string ResourceTargetNotConfigured = "resource_target_not_configured";   // 403
    public const string ResourceTargetSourceUnsupported = "resource_target_source_unsupported"; // 403
    public const string ResourceTargetMissing = "resource_target_missing";                // 400
    public const string ScopeRequirementNotSupported = "scope_requirement_not_supported"; // 403

    // ---- decisions returned by the central Authorization Service (403) -----------------------
    //
    // These are the service's vocabulary, not the proxy's. They are listed here so each one has
    // an explicit status mapping rather than relying on the fail-closed default, and so the
    // contract the proxy expects is readable in one place.
    public const string UnknownPermission = "unknown_permission";
    public const string NoGrant = "no_grant";
    public const string NotSelf = "not_self";
    public const string TargetMissing = "target_missing";
    public const string NoScopeRow = "no_scope_row";
    public const string TargetOutsideScope = "target_outside_scope";
    public const string Denied = "denied";

    // Proposed additions to the central contract; see the README. They describe a definite "no"
    // about the caller or the context, so they are denials (403) rather than dependency
    // failures. Note that UnknownUserAtAuthorizationService and UserDisabled do not become 401:
    // the caller presented a valid token, and inviting a retry with a fresh one would not help.
    public const string UnknownUser = "unknown_user";
    public const string UserDisabled = "user_disabled";
    public const string UnknownOrganization = "unknown_organization";
    public const string OrganizationDisabled = "organization_disabled";
    public const string UnknownProductAtAuthorizationService = "unknown_product";
    public const string ProductInactive = "product_inactive";
    public const string PermissionProductMismatch = "permission_product_mismatch";

    // ---- authorization dependency failures (503) ----------------------------------------------
    public const string AuthorizationServiceUnavailable = "authorization_service_unavailable";
    public const string AuthorizationServiceTimeout = "authorization_service_timeout";
    public const string AuthorizationServiceRejectedRequest = "authorization_service_rejected_request";
    public const string AuthorizationServiceInvalidResponse = "authorization_service_invalid_response";

    // ---- unexpected (500) ----------------------------------------------------------------------
    public const string InternalError = "internal_error";
}
