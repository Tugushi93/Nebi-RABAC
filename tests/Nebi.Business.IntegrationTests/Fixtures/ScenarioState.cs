using Nebi.AccessManagement.Core.PublicContracts;
using Nebi.Business.IntegrationTests.Clients;

namespace Nebi.Business.IntegrationTests.Fixtures;

/// <summary>
/// What one scenario is carrying: its application, its client, its tokens and its last answer.
/// </summary>
/// <remarks>
/// <para>
/// Reqnroll resolves one of these per scenario, so there is nothing shared between scenarios to
/// reset and nothing to leak. Steps read and write it instead of reaching for statics, which is
/// what keeps scenarios order-independent.
/// </para>
/// <para>
/// Identifiers created during a scenario are remembered under a short label — "the role", "the
/// group" — so Gherkin can say <c>the role</c> rather than repeating a generated identifier that
/// the business has no name for.
/// </para>
/// </remarks>
public sealed class ScenarioState : IAsyncDisposable
{
    private readonly Dictionary<string, string> _named = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _tokens = new(StringComparer.OrdinalIgnoreCase);

    public NebiApplication Application { get; private set; } = null!;

    public NebiClient Client { get; private set; } = null!;

    /// <summary>The user whose token is sent with the next administrative call.</summary>
    public string? ActingUserId { get; private set; }

    /// <summary>The last administrative response, for the Then steps to assert against.</summary>
    public NebiResponse? LastResponse { get; set; }

    /// <summary>The last authorization decision, for the Then steps to assert against.</summary>
    public AuthorizationDecision? LastDecision { get; set; }

    /// <summary>A suffix unique to this scenario, so an identifier it mints cannot collide.</summary>
    public string Nonce { get; } = Guid.NewGuid().ToString("n")[..8];

    private int _sequence;

    /// <summary>
    /// A counter for identifiers a scenario mints more than one of.
    /// </summary>
    /// <remarks>
    /// Two assignments of the same role to two groups need two identifiers, and deriving them
    /// from the role alone would collide.
    /// </remarks>
    public int NextSequence() => ++_sequence;

    private string[] _hostSettings = [];

    public async Task StartAsync(params string[] extraSettings)
    {
        _hostSettings = extraSettings;
        Application = await NebiApplication.StartAsync(extraSettings);
        Client = new NebiClient(Application);
    }

    /// <summary>Signs a user in and makes them the actor for subsequent administrative calls.</summary>
    public async Task ActAsAsync(string userId)
    {
        if (!_tokens.ContainsKey(userId))
        {
            _tokens[userId] = await Client.IssueTokenAsync(userId);
        }

        ActingUserId = userId;
    }

    /// <summary>
    /// Carries the whole configuration across into a freshly started application, with one
    /// change applied to it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is how a scenario changes something the Access Management API deliberately does not
    /// own. A user's account status belongs to the identity system: there is no endpoint for it,
    /// and inventing one to make a test possible would be adding production surface for the
    /// test's benefit. Instead the fixture reads the live configuration through the module's
    /// public read contract, applies the change to the tables, and starts the application again
    /// on them.
    /// </para>
    /// <para>
    /// Everything the scenario built so far survives, because it is in those tables — groups,
    /// roles, assignments, scope rows, memberships and the audit trail alike. Nothing is mocked:
    /// the new application is the same real host with the same real engine, and the tokens
    /// already issued stay valid because the signing key, issuer and audience are fixed.
    /// </para>
    /// </remarks>
    public async Task RestartWithAsync(Func<AccessConfigurationTables, AccessConfigurationTables> change)
    {
        var configuration = change(Application.CaptureConfiguration());

        Client.Dispose();
        await Application.DisposeAsync();

        Application = await NebiApplication.StartAsync(configuration, _hostSettings);
        Client = new NebiClient(Application);
    }

    /// <summary>Puts the scenario back to carrying no credential at all.</summary>
    /// <remarks>
    /// Needed because a feature may sign somebody in from its Background and then want to ask
    /// what an anonymous caller sees. Dropping the actor is what makes the next call anonymous;
    /// the issued tokens are kept so a later step can sign the same user back in cheaply.
    /// </remarks>
    public void SignOut() => ActingUserId = null;

    /// <summary>
    /// Makes an arbitrary string the credential of the next administrative call.
    /// </summary>
    /// <remarks>
    /// For the scenarios that present something which is not a token the application issued. The
    /// JWT bearer handler is the real one, so a forged value fails signature validation exactly
    /// as it would in production.
    /// </remarks>
    public void PresentForgedToken(string token)
    {
        const string nobody = "(forged)";

        _tokens[nobody] = token;
        ActingUserId = nobody;
    }

    /// <summary>The bearer token of the current actor, or null when nobody has signed in.</summary>
    public string? Token => ActingUserId is null ? null : _tokens[ActingUserId];

    /// <summary>The token of a specific user, which must already have signed in.</summary>
    public string TokenOf(string userId)
        => _tokens.TryGetValue(userId, out var token)
            ? token
            : throw new InvalidOperationException(
                $"No token for '{userId}'. Add a Given step that signs them in first.");

    public void Remember(string label, string value) => _named[label] = value;

    public string Recall(string label)
        => _named.TryGetValue(label, out var value)
            ? value
            : throw new InvalidOperationException(
                $"Nothing is remembered as '{label}'. A previous step should have created it.");

    public bool Knows(string label) => _named.ContainsKey(label);

    /// <summary>Resolves a Gherkin word to an identifier: a remembered label, or a literal.</summary>
    /// <remarks>
    /// <para>
    /// Lets a scenario write <c>the role</c> for something it created a moment ago and
    /// <c>role-a-crm-operator</c> for something the seed provides, without two sets of steps.
    /// </para>
    /// <para>
    /// <b>An unresolved label is an error, not a literal.</b> Anything written as <c>$name</c> or
    /// beginning with "the " is a reference to something a previous step created; if it is not
    /// remembered, the step that should have created it did not run or did not succeed. Passing
    /// the text through as an identifier would send the API a name nothing matches, and a
    /// scenario expecting a refusal would then pass for entirely the wrong reason.
    /// </para>
    /// </remarks>
    public string Resolve(string nameOrLabel)
    {
        if (_named.TryGetValue(nameOrLabel, out var value))
        {
            return value;
        }

        if (IsLabel(nameOrLabel))
        {
            throw new InvalidOperationException(
                $"'{nameOrLabel}' reads as a label but nothing is remembered under it. " +
                $"Remembered so far: {(_named.Count == 0 ? "(nothing)" : string.Join(", ", _named.Keys))}.");
        }

        return nameOrLabel;
    }

    /// <summary>Whether a Gherkin word is a reference to something a scenario created.</summary>
    private static bool IsLabel(string nameOrLabel)
        => nameOrLabel.StartsWith('$') ||
           nameOrLabel.StartsWith("the ", StringComparison.OrdinalIgnoreCase);

    public async ValueTask DisposeAsync()
    {
        Client?.Dispose();

        if (Application is not null)
        {
            await Application.DisposeAsync();
        }
    }
}
