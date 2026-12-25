namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Scopes.ConfigureAssignmentScope;

/// <param name="Scopes">
/// The complete reach of the assignment after this call. Sending the whole set rather than
/// appending one row makes the result of the call unambiguous and lets a narrowing change be made
/// in one commit, instead of leaving the assignment briefly reaching the union of old and new.
/// </param>
public sealed record ConfigureAssignmentScopeCommand(IReadOnlyList<ScopeRowRequest> Scopes);

/// <param name="Kind">Person, DirectoryGroup, EveryoneInOrganization, Self, Brand or AllBrandsOfOrganization.</param>
/// <param name="Value">
/// <para>
/// Required for Person, DirectoryGroup and Brand: it names the entity the row reaches, and an
/// empty or whitespace-only string names nothing.
/// </para>
/// <para>
/// Forbidden for Self, EveryoneInOrganization and AllBrandsOfOrganization, which take their
/// meaning from the asker and the assignment. Supplying one is refused rather than ignored: a
/// value there describes a reach the kind cannot express, and dropping it would store a broader
/// one than was asked for.
/// </para>
/// </param>
public sealed record ScopeRowRequest(string Kind, string? Value = null);
