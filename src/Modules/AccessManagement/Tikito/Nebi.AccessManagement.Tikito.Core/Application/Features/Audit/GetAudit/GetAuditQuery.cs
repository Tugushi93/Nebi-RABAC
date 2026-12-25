namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Audit.GetAudit;

/// <param name="Take">
/// How many records to return, newest first. Omitted means <see cref="DefaultPageSize"/>, and any
/// value is clamped to 1..500 by the handler: an unbounded administrative read of a table that
/// only grows is a denial of service waiting to be discovered.
/// </param>
public sealed record GetAuditQuery(int? Take = null)
{
    /// <summary>What a request that does not say how many records it wants gets.</summary>
    public const int DefaultPageSize = 100;
}
