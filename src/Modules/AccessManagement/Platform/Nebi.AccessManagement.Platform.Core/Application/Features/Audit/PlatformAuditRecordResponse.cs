namespace Nebi.AccessManagement.Platform.Core.Application.Features.Audit;

/// <summary>One administrative change, anywhere on the platform.</summary>
public sealed record PlatformAuditRecordResponse(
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
