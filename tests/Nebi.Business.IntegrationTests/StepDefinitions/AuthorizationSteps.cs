using Nebi.Business.IntegrationTests.Fixtures;
using Reqnroll;

namespace Nebi.Business.IntegrationTests.StepDefinitions;

/// <summary>
/// The question a product gateway asks, and the answer it gets.
/// </summary>
/// <remarks>
/// <para>
/// Every one of these goes over HTTP to the real <c>POST /authz/decide</c>, backed by the real
/// engine reading the real store. Nothing is mocked and no decision is computed in the test.
/// </para>
/// <para>
/// <b>Expected outcomes are written into the scenarios, not read back from the engine.</b> A
/// scenario says "then access is denied because no_scope_row" because that is what the agreed
/// business rules require; if the engine says otherwise the scenario fails, which is the entire
/// point of having them.
/// </para>
/// </remarks>
[Binding]
public sealed class AuthorizationSteps
{
    private readonly ScenarioState _state;

    public AuthorizationSteps(ScenarioState state) => _state = state;

    // ---- asking ---------------------------------------------------------------------------------

    [When("a gateway asks whether {string} may {string} in {string} of {string}")]
    public async Task WhenAGatewayAsks(string userId, string permissionKey, string productId, string organization)
        => _state.LastDecision = await _state.Client.DecideAsync(
            _state.Resolve(userId), _state.Resolve(organization), productId, permissionKey);

    [When("a gateway asks whether {string} may {string} on {string} {string} in {string} of {string}")]
    public async Task WhenAGatewayAsksAboutATarget(
        string userId, string permissionKey, string targetType, string targetId,
        string productId, string organization)
        => _state.LastDecision = await _state.Client.DecideAsync(
            _state.Resolve(userId),
            _state.Resolve(organization),
            productId,
            permissionKey,
            targetType,
            _state.Resolve(targetId));

    [When("a gateway asks whether {string} may {string} in {string} of {string} with correlation {string}")]
    public async Task WhenAGatewayAsksWithCorrelation(
        string userId, string permissionKey, string productId, string organization, string correlationId)
        => _state.LastDecision = await _state.Client.DecideAsync(
            _state.Resolve(userId), _state.Resolve(organization), productId, permissionKey,
            correlationId: correlationId);

    [When("a gateway asks a decision with no permission key for {string} in {string} of {string}")]
    public async Task WhenAGatewayAsksAnIncompleteQuestion(string userId, string productId, string organization)
        => _state.LastDecision = await _state.Client.DecideAsync(
            _state.Resolve(userId), _state.Resolve(organization), productId, permissionKey: string.Empty);

    [When("a gateway asks with the service token {string} whether {string} may {string} in {string} of {string}")]
    public async Task WhenAGatewayAsksWithAServiceToken(
        string serviceToken, string userId, string permissionKey, string productId, string organization)
        => _state.LastDecision = await _state.Client.DecideAsync(
            _state.Resolve(userId), _state.Resolve(organization), productId, permissionKey,
            serviceToken: serviceToken);

    // ---- asserting ------------------------------------------------------------------------------

    [Then("access is allowed")]
    public void ThenAccessIsAllowed()
    {
        var decision = RequireVerdict();

        Assert.True(
            decision.Allowed,
            $"Expected access to be allowed, but it was refused. {decision.Describe()}");
    }

    [Then("access is denied")]
    public void ThenAccessIsDenied()
    {
        // A 200 only means the service answered. The verdict is in the body, and RequireVerdict
        // is what keeps the two apart — an empty body, a missing 'allowed', a non-boolean
        // 'allowed' or a 4xx all fail here rather than being read as a denial.
        var decision = RequireVerdict();

        Assert.False(
            decision.Allowed,
            $"Expected access to be denied, but it was allowed. {decision.Describe()}");
    }

    [Then("the decision is a well-formed verdict")]
    public void ThenTheDecisionIsWellFormed() => RequireVerdict();

    [Then("the reason is {string}")]
    public void ThenTheReasonIs(string reason)
    {
        var decision = RequireVerdict();

        Assert.True(
            string.Equals(decision.Reason, reason, StringComparison.Ordinal),
            $"Expected reason '{reason}', got '{decision.Reason}'. {decision.Describe()}");
    }

    [Then("access is granted through assignment {string}")]
    public void ThenAccessIsGrantedThrough(string assignment)
    {
        var decision = RequireVerdict();
        var expected = _state.Resolve(assignment);

        Assert.True(
            decision.Via.Contains(expected, StringComparer.OrdinalIgnoreCase),
            $"Expected the decision to come through '{expected}', but via was " +
            $"[{string.Join(", ", decision.Via)}]. {decision.Describe()}");
    }

    [Then("no assignment is reported")]
    public void ThenNoAssignmentIsReported()
    {
        var decision = RequireVerdict();

        Assert.True(
            decision.Via.Count == 0,
            $"Expected via to be empty — nothing the user holds carried the permission — but got " +
            $"[{string.Join(", ", decision.Via)}].");
    }

    [Then("the assignments considered were {string}")]
    public void ThenTheAssignmentsConsideredWere(string assignments)
    {
        var decision = RequireVerdict();

        var expected = PlatformSteps.Split(assignments)
            .Select(_state.Resolve)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();

        var actual = decision.Via.OrderBy(id => id, StringComparer.Ordinal).ToArray();

        Assert.True(
            expected.SequenceEqual(actual, StringComparer.OrdinalIgnoreCase),
            $"Expected via to be exactly [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}].");
    }

    [Then("the decision endpoint answers HTTP {int}")]
    public void ThenTheDecisionEndpointAnswers(int status)
    {
        var decision = Decision();

        Assert.True(
            decision.Response.StatusCode == status,
            $"Expected HTTP {status} from the decision endpoint, got {decision.Response.Describe()}");
    }

    [Then("no verdict is offered")]
    public void ThenNoVerdictIsOffered()
    {
        var decision = Decision();

        Assert.False(
            decision.IsVerdict,
            $"A malformed or unauthenticated request must not be answered with a verdict: a gateway " +
            $"would read it as a denial rather than as a failure. Got {decision.Describe()}");

        Assert.False(
            decision.Response.Body.Contains("\"allowed\"", StringComparison.Ordinal),
            $"The response carried an 'allowed' field although it was not a decision. " +
            decision.Response.Describe());
    }

    [Then("the correlation identifier is echoed as {string}")]
    public void ThenTheCorrelationIdentifierIsEchoed(string correlationId)
    {
        var decision = RequireVerdict();

        Assert.True(
            decision.CorrelationId == correlationId,
            $"Expected the correlation identifier '{correlationId}' to be echoed, got '{decision.CorrelationId}'.");
    }

    private Clients.AuthorizationDecision Decision()
        => _state.LastDecision
           ?? throw new InvalidOperationException("No decision has been asked for yet in this scenario.");

    /// <summary>
    /// The last decision, insisting that it was actually a decision.
    /// </summary>
    /// <remarks>
    /// Every assertion about allow, deny, reason or via goes through here. The decision contract
    /// says a verdict is HTTP 200 carrying a boolean <c>allowed</c>, a non-empty <c>reason</c>
    /// and, when present, a <c>via</c> array of strings. Anything else is a failure to decide,
    /// and treating it as one of the two verdicts is precisely the false positive this guards.
    /// </remarks>
    private Clients.AuthorizationDecision RequireVerdict()
    {
        var decision = Decision();

        Assert.True(
            decision.Response.StatusCode == 200,
            $"A verdict must be answered with HTTP 200. {decision.Response.Describe()}");

        Assert.True(decision.IsVerdict, $"The decision endpoint did not answer a usable verdict: {decision.Describe()}");

        return decision;
    }
}
