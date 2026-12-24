using Nebi.AccessManagement.CRM.Core.Domain;
using Nebi.AccessManagement.Core.Domain.Ports;

namespace Nebi.AccessManagement.CRM.Core.Application.Abstractions;

/// <summary>
/// What a CRM administrative operation runs as: who is asking, and in which organization.
/// </summary>
/// <remarks>
/// <para>
/// There is no product in this record, and that is the point. The product is
/// <see cref="CrmProduct.Id"/>, fixed by this type, so a caller cannot name a
/// different one and a CRM handler cannot be reached carrying another product. The old
/// <c>productId</c> query parameter could be set to anything; this cannot be set at all.
/// </para>
/// <para>
/// The actor is never read from a body, a header or a query. It comes from the authenticated
/// principal, and the controller is the only thing that puts it here.
/// </para>
/// </remarks>
public sealed record CrmRequestContext(string ActorId, string OrganizationId, string? CorrelationId)
{
    /// <summary>Always <see cref="CrmProduct.Id"/>.</summary>
    public string ProductId => CrmProduct.Id;

    public CommitContext ToCommitContext() => new(ActorId, ProductId, OrganizationId, CorrelationId);
}
