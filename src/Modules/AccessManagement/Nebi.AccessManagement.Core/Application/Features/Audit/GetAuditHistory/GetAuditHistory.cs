using Nebi.AccessManagement.Core.Domain.Ports;

namespace Nebi.AccessManagement.Core.Application.Features.Audit.GetAuditHistory;

public sealed record AuditRecordResponse(
    string AuditId,
    string ActorId,
    string? ProductId,
    string? OrganizationId,
    string Action,
    string EntityType,
    string EntityId,
    DateTimeOffset TimestampUtc,
    string? CorrelationId,
    string? PreviousValue,
    string? NewValue);

/// <summary>
/// The administrative change history for one product and organization.
/// </summary>
/// <remarks>
/// This is the administrative audit, not authorization decision telemetry. Decisions are high
/// volume, are interesting in aggregate, and go to metrics and logs. Configuration changes are
/// rare, are interesting individually, and are read here. Mixing them would bury the second in
/// the first.
/// </remarks>
internal sealed class GetAuditHistoryHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public GetAuditHistoryHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<IReadOnlyList<AuditRecordResponse>> Handle(AccessContext context, int take = 100)
    {
        var guard = _guard.Require(context, AdministrativePermissions.AuditRead);
        if (!guard.Succeeded)
        {
            return OperationResult<IReadOnlyList<AuditRecordResponse>>.From(guard);
        }

        var records = _store.Read().AuditRecords
            .Where(record =>
                Same(record.ProductId, context.ProductId) && Same(record.OrganizationId, context.OrganizationId))
            .OrderByDescending(record => record.TimestampUtc)
            .ThenByDescending(record => record.AuditId, StringComparer.Ordinal)
            .Take(Math.Clamp(take, 1, 500))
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

    private static bool Same(string? left, string? right)
        => left is not null && right is not null && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
