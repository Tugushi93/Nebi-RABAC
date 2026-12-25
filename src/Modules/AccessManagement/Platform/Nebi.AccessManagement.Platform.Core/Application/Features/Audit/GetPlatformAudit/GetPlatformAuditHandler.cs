using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.Audit;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.Audit.GetPlatformAudit;

/// <summary>
/// The administrative history across every organization.
/// </summary>
/// <remarks>
/// The organization-scoped audit stays as it is: an organization administrator reads their own
/// organization and nothing else. This is the view that can answer "who changed what, anywhere",
/// including the platform operations that have no acting organization of their own.
/// </remarks>
public sealed class GetPlatformAuditHandler
{
    private readonly PlatformGuard _guard;

    public GetPlatformAuditHandler(PlatformGuard guard) => _guard = guard;

    public OperationResult<IReadOnlyList<PlatformAuditRecordResponse>> Handle(string actorId, GetPlatformAuditQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<IReadOnlyList<PlatformAuditRecordResponse>>.From(guard);
        }

        var view = guard.Value!;

        var records = view.AuditRecords
            .Where(record => query.OrganizationId is null || Identifiers.Same(record.OrganizationId, query.OrganizationId))
            .Where(record => query.ProductId is null || Identifiers.Same(record.ProductId, query.ProductId))
            .OrderByDescending(record => record.AuditId, StringComparer.Ordinal)
            .Take(Math.Clamp(query.Take ?? 100, 1, 500))
            .Select(record => new PlatformAuditRecordResponse(
                record.AuditId,
                record.ActorId,
                record.ProductId,
                record.OrganizationId,
                record.Action,
                record.EntityType,
                record.EntityId,
                record.TimestampUtc,
                record.CorrelationId,
                record.PreviousValue,
                record.NewValue))
            .ToArray();

        return OperationResult<IReadOnlyList<PlatformAuditRecordResponse>>.Success(records);
    }
}
