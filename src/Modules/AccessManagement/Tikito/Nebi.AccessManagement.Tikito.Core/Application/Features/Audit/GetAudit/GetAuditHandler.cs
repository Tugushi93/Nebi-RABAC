using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Tikito.Core.Application;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Audit;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Audit.GetAudit;

/// <summary>
/// The administrative change history for Tikito in one organization.
/// </summary>
/// <remarks>
/// This is the administrative audit, not authorization decision telemetry. Decisions are high
/// volume, are interesting in aggregate, and go to metrics and logs. Configuration changes are
/// rare, are interesting individually, and are read here. Mixing them would bury the second in
/// the first.
/// </remarks>
public sealed class GetAuditHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public GetAuditHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<IReadOnlyList<AuditRecordResponse>> Handle(TikitoRequestContext context, GetAuditQuery query)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(query);

        var guard = _guard.Require(context, AdministrativePermissions.AuditRead);
        if (!guard.Succeeded)
        {
            return OperationResult<IReadOnlyList<AuditRecordResponse>>.From(guard);
        }

        var records = _store.Read().AuditRecords
            .Where(record =>
                Identifiers.Same(record.ProductId, context.ProductId) &&
                Identifiers.Same(record.OrganizationId, context.OrganizationId))
            .OrderByDescending(record => record.TimestampUtc)
            .ThenByDescending(record => record.AuditId, StringComparer.Ordinal)
            .Take(Math.Clamp(query.Take ?? GetAuditQuery.DefaultPageSize, 1, 500))
            .Select(record => new AuditRecordResponse(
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

        return OperationResult<IReadOnlyList<AuditRecordResponse>>.Success(records);
    }
}
