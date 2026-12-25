using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.PublicContracts;

namespace Nebi.AccessManagement.MockData.Domain.Ports;

/// <summary>
/// The authoritative store of access configuration.
/// </summary>
/// <remarks>
/// <para>
/// Reads are lock-free and always see one complete published configuration. Writes are
/// serialised: a commit takes the current tables, hands a private draft to the use case,
/// validates the result, and publishes it as a whole. If validation refuses, nothing is
/// published and the previous configuration remains in force.
/// </para>
/// <para>
/// There is one store. AccessManagement writes it and Authorization reads it through the module's
/// public read contract, so the two always see the same configuration and there is no second
/// copy to keep in step.
/// </para>
/// </remarks>
public interface IAccessConfigurationStore
{
    /// <summary>The current configuration. Never changes once returned.</summary>
    AccessConfigurationView Read();

    /// <summary>
    /// Applies a change atomically.
    /// </summary>
    /// <param name="context">Who is changing what, for the audit record.</param>
    /// <param name="mutate">
    /// Edits a private draft and reports what it did. Runs under the commit lock, so it sees a
    /// draft nobody else is editing. It must not capture or publish the draft.
    /// </param>
    OperationResult Commit(CommitContext context, Func<AccessConfigurationDraft, MutationOutcome> mutate);
}

/// <summary>Who performed an administrative change, and in what context.</summary>
public sealed record CommitContext(
    string ActorId,
    string? ProductId,
    string? OrganizationId,
    string? CorrelationId);

/// <summary>
/// What a use case did to the draft.
/// </summary>
/// <param name="Audit">
/// The audit entry for a successful change. Required on success: a configuration change that
/// left no administrative trace is not a change this system is willing to make.
/// </param>
public sealed record MutationOutcome(OperationResult Result, AuditEntry? Audit)
{
    public static MutationOutcome Changed(AuditEntry audit) => new(OperationResult.Success(), audit);

    public static MutationOutcome Rejected(OperationResult failure) => new(failure, null);
}

/// <summary>The description of one change, written into the audit history by the store.</summary>
/// <param name="PreviousValue">Absent for a creation.</param>
/// <param name="NewValue">Absent for a deletion.</param>
public sealed record AuditEntry(
    string Action,
    string EntityType,
    string EntityId,
    string? PreviousValue = null,
    string? NewValue = null);
