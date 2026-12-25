using Nebi.Business.IntegrationTests.Fixtures;
using Reqnroll;

namespace Nebi.Business.IntegrationTests.Hooks;

/// <summary>
/// Starts a whole application before each scenario and stops it after.
/// </summary>
/// <remarks>
/// <para>
/// This is the entire isolation strategy, and it is deliberately the blunt one. The access
/// configuration store lives in the host, so a new host is a freshly seeded store: a scenario
/// cannot observe what another wrote, cannot depend on running order, and needs no teardown
/// script that could itself fail and poison the next run.
/// </para>
/// <para>
/// It costs roughly a tenth of a second per scenario. That is a price worth paying for being able
/// to say, without qualification, that a green run means every scenario passed on its own terms.
/// </para>
/// <para>
/// A scenario tagged <c>@service-token</c> gets a host whose decision endpoint demands the
/// service credential, which is how the deployed configuration is exercised without changing it
/// for everything else.
/// </para>
/// </remarks>
[Binding]
public sealed class ScenarioHooks
{
    /// <summary>The credential the <c>@service-token</c> scenarios configure and present.</summary>
    public const string ServiceToken = "scenario-gateway-token";

    private const string ServiceTokenTag = "service-token";

    private const string ExtendedSeedTag = "extended-seed";

    private readonly ScenarioState _state;
    private readonly ScenarioContext _scenario;

    public ScenarioHooks(ScenarioState state, ScenarioContext scenario)
    {
        _state = state;
        _scenario = scenario;
    }

    [BeforeScenario(Order = 0)]
    public Task StartApplicationAsync()
    {
        var settings = new List<string>();
        if (_scenario.ScenarioInfo.Tags.Contains(ServiceTokenTag, StringComparer.OrdinalIgnoreCase))
        {
            settings.Add($"--AuthorizationApi:RequiredServiceToken={ServiceToken}");
        }

        if (_scenario.ScenarioInfo.Tags.Contains(ExtendedSeedTag, StringComparer.OrdinalIgnoreCase))
        {
            settings.Add("--Seed:Profile=Extended");
        }

        return _state.StartAsync([.. settings]);
    }

    [AfterScenario(Order = 100)]
    public async Task StopApplicationAsync() => await _state.DisposeAsync();
}
