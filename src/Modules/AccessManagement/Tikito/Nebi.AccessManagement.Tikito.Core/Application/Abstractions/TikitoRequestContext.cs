using Nebi.AccessManagement.Tikito.Core.Domain;
using Nebi.AccessManagement.MockData.Domain.Ports;

namespace Nebi.AccessManagement.Tikito.Core.Application.Abstractions;

/// <summary>
/// What a Tikito administrative operation runs as: who is asking, and in which organization.
/// </summary>
/// <remarks>
/// <para>
/// There is no product in this record, and that is the point. The product is
/// <see cref="TikitoProduct.Id"/>, fixed by this type, so a caller cannot name a
/// different one and a Tikito handler cannot be reached carrying another product. The old
/// <c>productId</c> query parameter could be set to anything; this cannot be set at all.
/// </para>
/// <para>
/// The actor is never read from a body, a header or a query. It comes from the authenticated
/// principal, and the controller is the only thing that puts it here.
/// </para>
/// </remarks>
/// <param name="AssertedOrganizationIds">
/// The organizations the caller's session asserts (the <c>org</c> claims). The request may act
/// only in one of them; <c>null</c> when the caller is not an HTTP session, such as a test
/// composing the use cases directly.
/// </param>
public sealed record TikitoRequestContext(
    string ActorId,
    string OrganizationId,
    string? CorrelationId,
    IReadOnlyList<string>? AssertedOrganizationIds = null)
{
    /// <summary>Always <see cref="TikitoProduct.Id"/>.</summary>
    public string ProductId => TikitoProduct.Id;

    public CommitContext ToCommitContext() => new(ActorId, ProductId, OrganizationId, CorrelationId);
}
