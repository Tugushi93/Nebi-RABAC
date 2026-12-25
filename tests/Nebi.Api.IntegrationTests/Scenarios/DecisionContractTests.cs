using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Nebi.Api.IntegrationTests.Infrastructure;

namespace Nebi.Api.IntegrationTests.Scenarios;

/// <summary>
/// The wire contract of <c>POST /authz/decide</c>, asserted field by field.
/// </summary>
/// <remarks>
/// Each Nebi product runs its own gateway and calls this endpoint. The gateway is a separate
/// deployable, so nothing a compiler can see connects its request type to this one — the shape on
/// the wire is the entire agreement, and these tests are where it is written down.
/// </remarks>
public class DecisionContractTests : IAsyncLifetime
{
    private readonly NebiApiTestEnvironment _environment = new();

    public Task InitializeAsync() => _environment.InitializeAsync();

    public Task DisposeAsync() => _environment.DisposeAsync();

    [Fact]
    public async Task The_Authorization_Service_answers_the_contract_a_gateway_sends()
    {
        var response = await _environment.Decisions.PostAsync(
            "/authz/decide",
            new StringContent(
                """
                {
                  "userId": "user-nino",
                  "organizationId": "org-a",
                  "productId": "hr",
                  "permissionKey": "hr.employee.update",
                  "correlationId": "contract-check",
                  "target": { "type": "Person", "id": "emp-a-finance-1" }
                }
                """,
                Encoding.UTF8,
                "application/json"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

        Assert.True(body.GetProperty("allowed").GetBoolean());
        Assert.Equal("allowed", body.GetProperty("reason").GetString());

        // The caller's correlation identifier comes back unchanged, so a gateway can tie the
        // verdict to the request it was asked about.
        Assert.Equal("contract-check", body.GetProperty("correlationId").GetString());

        Assert.Equal(JsonValueKind.Array, body.GetProperty("via").ValueKind);
    }

    [Fact]
    public async Task An_incomplete_decision_request_is_not_answered_with_a_verdict()
    {
        // A malformed request is not a denial. Answering 400 keeps it out of the allow and deny
        // vocabulary entirely, so a gateway cannot mistake "I could not ask" for "no".
        var response = await _environment.Decisions.PostAsJsonAsync(
            "/authz/decide",
            new { userId = "user-nino" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_permission_the_user_does_not_hold_is_refused_with_a_reason()
    {
        var answer = await _environment.DecideAsync("user-bidzina", "org-a", "hr", "hr.employee.list");

        Assert.False(answer.Allowed);
        Assert.Equal("no_grant", answer.Reason);
    }

    [Fact]
    public async Task A_user_who_is_not_a_member_of_the_organization_is_refused()
    {
        // Mariam belongs to org-b only. Membership is checked before anything else, so this is
        // not a missing assignment: it is a question that should never have been asked of org-a.
        var answer = await _environment.DecideAsync("user-mariam", "org-a", "hr", "hr.employee.list");

        Assert.False(answer.Allowed);
        Assert.Equal("organization_not_a_member", answer.Reason);
    }

    [Fact]
    public async Task A_permission_with_no_scope_dimension_needs_no_target_at_all()
    {
        // hr.profile.read declares no scope dimension, so the request carries no target and the
        // engine consults no scope row. (hr.employee.list is a collection permission over people
        // and is resolved through /authz/resolve-scope instead.)
        var answer = await _environment.DecideAsync("user-nino", "org-a", "hr", "hr.profile.read");

        Assert.True(answer.Allowed);
        Assert.Equal("allowed", answer.Reason);
        Assert.NotEmpty(answer.Via);
    }
}
