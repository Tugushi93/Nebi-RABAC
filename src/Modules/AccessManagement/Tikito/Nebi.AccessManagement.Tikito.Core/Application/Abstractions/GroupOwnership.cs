using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Services;

namespace Nebi.AccessManagement.Tikito.Core.Application.Abstractions;

/// <summary>
/// Whether a group is this context to read or change.
/// </summary>
/// <remarks>
/// Both halves matter. The product half keeps Tikito out of another product groups; the
/// organization half is the tenant boundary. A group failing either is reported as absent rather
/// than as forbidden, because within this context it does not exist, and saying "forbidden" would
/// confirm that somebody else group is there.
/// </remarks>
internal static class GroupOwnership
{
    public static bool BelongsTo(Group group, TikitoRequestContext context)
        => Identifiers.Same(group.ProductId, context.ProductId) &&
           Identifiers.Same(group.OrganizationId, context.OrganizationId);
}
