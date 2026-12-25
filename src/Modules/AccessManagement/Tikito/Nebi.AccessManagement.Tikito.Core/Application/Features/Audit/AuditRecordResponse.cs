namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Audit;

/// <summary>One administrative change, as the Tikito audit history presents it.</summary>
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
