using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Services;

namespace Nebi.AccessManagement.Tikito.Core.Application.Abstractions;

/// <summary>Whether a role is this context to act on.</summary>
internal static class RoleOwnership
{
    /// <summary>True only when the role belongs to BOTH the organization and the product in context.</summary>
    /// <remarks>
    /// Every role lookup in this module goes through here, so a role of another organization is
    /// answered "not found" exactly as a role of another product is: the caller learns nothing
    /// about it, and cannot read, rename, delete or re-permission it.
    /// </remarks>
    public static bool BelongsTo(Role role, TikitoRequestContext context)
        => Identifiers.Same(role.ProductId, context.ProductId) &&
           Identifiers.Same(role.OrganizationId, context.OrganizationId);
}
