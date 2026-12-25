using System.Text.Json;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.Business.IntegrationTests.Clients;

namespace Nebi.Business.IntegrationTests.Fixtures;

/// <summary>
/// Everything one scenario accumulates: the application it runs against, who is acting, the
/// sessions opened so far, and what the last call answered.
/// </summary>
/// <remarks>
/// <para>
/// A session is a development token for one user in one organization and one application
/// context, exactly as the identity provider will issue it. The administrative steps open an
/// <c>access-management</c> session in the organization the user acts in; a scenario that needs
/// a session elsewhere, or a business product token, says so explicitly.
/// </para>
/// <para>
/// Sessions are cached per user, organization and context for the life of the scenario, which is
/// what lets a scenario prove that a configuration change takes effect on the next request with
/// no new token: the token is issued once and reused.
/// </para>
/// </remarks>
public sealed class ScenarioState : IAsyncDisposable
{
    private readonly Dictionary<string, string> _named = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _tokens = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string[]>? _eligibleOrganizations;

    public NebiApplication Application { get; private set; } = null!;

    public NebiClient Client { get; private set; } = null!;

    /// <summary>The key of the session the next call uses, or null when nobody is signed in.</summary>
    public string? ActingSession { get; private set; }

    public string? ActingUserId { get; private set; }

    public NebiResponse? LastResponse { get; set; }

    public AuthorizationDecision? LastDecision { get; set; }

    public ScopeResolution? LastScope { get; set; }

    public string Nonce { get; } = Guid.NewGuid().ToString("n")[..8];

    private int _sequence;

    public int NextSequence() => ++_sequence;

    private string[] _hostSettings = [];

    public async Task StartAsync(params string[] extraSettings)
    {
        _hostSettings = extraSettings;
        Application = await NebiApplication.StartAsync(extraSettings);
        Client = new NebiClient(Application);
    }

    /// <summary>
    /// Opens (or reuses) an administrative session for the user in the given organization, or in
    /// the one organization they eligibly belong to when none is given.
    /// </summary>
    public async Task ActAsAsync(string userId, string? organizationId = null, string productId = NebiClient.AdministrativeContext)
    {
        if (organizationId is null)
        {
            // A session opened earlier in this scenario is reused as it is, whatever the
            // configuration says now: that is how a scenario proves that a change made after
            // sign-in is refused on the next request without the token changing.
            var existing = _tokens.Keys.FirstOrDefault(candidate =>
                candidate.StartsWith(userId + "|", StringComparison.OrdinalIgnoreCase) &&
                candidate.EndsWith("|" + productId, StringComparison.OrdinalIgnoreCase));

            if (existing is not null)
            {
                ActingSession = existing;
                ActingUserId = userId;
                return;
            }

            organizationId = await DefaultOrganizationAsync(userId);
        }

        var key = SessionKey(userId, organizationId, productId);

        if (!_tokens.ContainsKey(key))
        {
            _tokens[key] = await Client.IssueTokenAsync(userId, organizationId, productId);
        }

        ActingSession = key;
        ActingUserId = userId;
    }

    /// <summary>
    /// The organization a bare "signed in" means for this user: the only eligible membership, or
    /// the first by identifier when there are several. Platform authority has none.
    /// </summary>
    private async Task<string?> DefaultOrganizationAsync(string userId)
    {
        _eligibleOrganizations ??= await LoadEligibleOrganizationsAsync();

        if (!_eligibleOrganizations.TryGetValue(userId, out var organizations) || organizations.Length == 0)
        {
            // A user with no eligible membership: a platform administrator, or somebody whose
            // memberships are all switched off. The token request decides which; a refusal
            // surfaces as the failure it is.
            return null;
        }

        return organizations[0];
    }

    private async Task<Dictionary<string, string[]>> LoadEligibleOrganizationsAsync()
    {
        var response = await Client.GetDevelopmentUsersAsync();

        if (!response.IsSuccess)
        {
            throw new InvalidOperationException($"Could not list the development users. {response.Describe()}");
        }

        return response.Json.EnumerateArray().ToDictionary(
            user => user.GetProperty("userId").GetString()!,
            user => user.GetProperty("organizations").EnumerateArray()
                .Where(membership => membership.GetProperty("eligibleForToken").GetBoolean())
                .Select(membership => membership.GetProperty("organizationId").GetString()!)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToArray(),
            StringComparer.OrdinalIgnoreCase);
    }

    public async Task RestartWithAsync(Func<AccessConfigurationTables, AccessConfigurationTables> change)
    {
        var configuration = change(Application.CaptureConfiguration());

        Client.Dispose();
        await Application.DisposeAsync();

        Application = await NebiApplication.StartAsync(configuration, _hostSettings);
        Client = new NebiClient(Application);

        // The configuration changed underneath; what was eligible may not be any more.
        _eligibleOrganizations = null;
    }

    public void SignOut()
    {
        ActingSession = null;
        ActingUserId = null;
    }

    public void PresentForgedToken(string token)
    {
        const string nobody = "(forged)";

        _tokens[nobody] = token;
        ActingSession = nobody;
        ActingUserId = nobody;
    }

    /// <summary>The bearer token of the acting session, or null when nobody is signed in.</summary>
    public string? Token => ActingSession is null ? null : _tokens[ActingSession];

    public string TokenOf(string userId, string? organizationId = null, string productId = NebiClient.AdministrativeContext)
    {
        if (organizationId is null)
        {
            // The one session this user opened, whichever organization it was for.
            var match = _tokens.Keys.FirstOrDefault(key => key.StartsWith(userId + "|", StringComparison.OrdinalIgnoreCase) && key.EndsWith("|" + productId, StringComparison.OrdinalIgnoreCase));

            return match is not null
                ? _tokens[match]
                : throw new InvalidOperationException($"No session for '{userId}'. Add a Given step that signs them in first.");
        }

        return _tokens.TryGetValue(SessionKey(userId, organizationId, productId), out var token)
            ? token
            : throw new InvalidOperationException(
                $"No session for '{userId}' in '{organizationId}' for '{productId}'. Add a Given step that signs them in first.");
    }

    private static string SessionKey(string userId, string? organizationId, string productId)
        => $"{userId}|{organizationId ?? string.Empty}|{productId}";

    public void Remember(string label, string value) => _named[label] = value;

    public string Recall(string label)
        => _named.TryGetValue(label, out var value)
            ? value
            : throw new InvalidOperationException(
                $"Nothing is remembered as '{label}'. A previous step should have created it.");

    public bool Knows(string label) => _named.ContainsKey(label);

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
