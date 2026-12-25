using Microsoft.Extensions.Logging;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;

namespace Nebi.AccessManagement.Platform.Infrastructure.Persistence;

/// <summary>
/// The authoritative in-memory store of access configuration.
/// </summary>
/// <remarks>
/// <para><b>Concurrency.</b> There is exactly one published view, held in a single field. Readers
/// take it with one volatile read and never block; whatever they hold stays valid for as long as
/// they hold it. Writers serialise on a lock, so only one commit is ever in flight.
/// </para>
/// <para><b>Transaction.</b> A commit copies the current tables into a private draft, lets the
/// use case edit it, validates the whole result, and only then publishes it with a single
/// reference assignment. The three failure points all leave the published configuration
/// untouched: the use case can reject, validation can refuse, and an exception unwinds before the
/// assignment. There is no state in which half a change is visible.
/// </para>
/// <para><b>Visibility.</b> A decision that starts after a commit returns sees the new
/// configuration; one that started before it sees the old one and finishes on it. There is no
/// cache to invalidate and no replication to wait for, because both modules read this one store.
/// </para>
/// <para><b>Cost.</b> Every commit copies every table and rebuilds every index. That is
/// deliberate at this size and is the reason reads need no locking at all. It is also the first
/// thing that changes when this becomes a database.
/// </para>
/// </remarks>
internal sealed class InMemoryAccessConfigurationStore : IAccessConfigurationStore, IAccessConfigurationReader
{
    private readonly Lock _commitLock = new();
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<InMemoryAccessConfigurationStore> _logger;

    private volatile AccessConfigurationView _current;

    public InMemoryAccessConfigurationStore(
        AccessConfigurationTables initial,
        TimeProvider timeProvider,
        ILogger<InMemoryAccessConfigurationStore> logger)
    {
        ArgumentNullException.ThrowIfNull(initial);

        _timeProvider = timeProvider;
        _logger = logger;

        var seedDraft = new AccessConfigurationDraft(initial);
        var seedErrors = AccessConfigurationValidator.Validate(seedDraft);

        if (seedErrors.Count > 0)
        {
            // A seed that does not satisfy the invariants would publish a configuration the
            // module promises cannot exist. Failing here beats serving decisions from it.
            throw new InvalidOperationException(
                "The seeded access configuration is invalid:" + Environment.NewLine +
                string.Join(Environment.NewLine, seedErrors.Select(error => "  - " + error)));
        }

        _current = new AccessConfigurationView(initial with { Revision = 1 });
    }

    public AccessConfigurationView GetCurrent() => _current;

    public AccessConfigurationView Read() => _current;

    public OperationResult Commit(CommitContext context, Func<AccessConfigurationDraft, MutationOutcome> mutate)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(mutate);

        lock (_commitLock)
        {
            var baseline = _current;
            var draft = new AccessConfigurationDraft(ToTables(baseline));

            var outcome = mutate(draft);
            if (!outcome.Result.Succeeded)
            {
                return outcome.Result;
            }

            if (outcome.Audit is null)
            {
                // Every successful change is audited. A use case that reports success without an
                // audit entry is a bug, and publishing it would lose the record permanently.
                throw new InvalidOperationException(
                    "A successful configuration change produced no audit entry. This is a defect in the use case.");
            }

            var revision = baseline.Revision + 1;
            draft.AuditRecords.Add(BuildAuditRecord(context, outcome.Audit, revision));

            var errors = AccessConfigurationValidator.Validate(draft);
            if (errors.Count > 0)
            {
                _logger.LogWarning(
                    "Refused configuration change {Action} on {EntityType} {EntityId} by {ActorId}: {Errors}",
                    outcome.Audit.Action,
                    outcome.Audit.EntityType,
                    outcome.Audit.EntityId,
                    context.ActorId,
                    string.Join("; ", errors));

                return OperationResult.Failure(
                    OperationErrorCodes.InvariantViolated,
                    "The change would leave the access configuration invalid: " + string.Join("; ", errors));
            }

            // The single point at which a change becomes visible.
            _current = new AccessConfigurationView(draft.ToTables(revision));

            _logger.LogInformation(
                "Committed revision {Revision}: {Action} on {EntityType} {EntityId} by {ActorId} " +
                "in {ProductId}/{OrganizationId}. CorrelationId: {CorrelationId}.",
                revision,
                outcome.Audit.Action,
                outcome.Audit.EntityType,
                outcome.Audit.EntityId,
                context.ActorId,
                context.ProductId,
                context.OrganizationId,
                context.CorrelationId);

            return OperationResult.Success();
        }
    }

    private AuditRecord BuildAuditRecord(CommitContext context, AuditEntry entry, long revision) => new(
        AuditId: $"audit-{revision:D6}",
        ActorId: context.ActorId,
        ProductId: context.ProductId,
        OrganizationId: context.OrganizationId,
        Action: entry.Action,
        EntityType: entry.EntityType,
        EntityId: entry.EntityId,
        TimestampUtc: _timeProvider.GetUtcNow(),
        CorrelationId: context.CorrelationId,
        PreviousValue: entry.PreviousValue,
        NewValue: entry.NewValue);

    /// <summary>
    /// A commit starts from exactly what readers are seeing, rather than from a separately
    /// tracked copy that could drift from it.
    /// </summary>
    private static AccessConfigurationTables ToTables(AccessConfigurationView view) => view.Tables;
}
