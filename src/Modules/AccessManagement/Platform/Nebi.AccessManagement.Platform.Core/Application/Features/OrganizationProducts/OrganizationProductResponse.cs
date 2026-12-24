namespace Nebi.AccessManagement.Platform.Core.Application.Features.OrganizationProducts;

/// <param name="Status">
/// The organization subscription status, or <c>NotEnabled</c> when there is no row at all.
/// </param>
/// <param name="Available">
/// Both halves of availability: the product is globally active AND this organization
/// subscription to it is active.
/// </param>
public sealed record OrganizationProductResponse(
    string OrganizationId,
    string ProductId,
    string ProductName,
    string AuthorizationMode,
    string ProductStatus,
    string Status,
    bool Available);
