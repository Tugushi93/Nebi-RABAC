using System.Text.Json;
using Nebi.Api.IntegrationTests.Infrastructure;

namespace Nebi.Api.IntegrationTests.Scenarios;

/// <summary>
/// What the generated OpenAPI document says about authentication.
/// </summary>
/// <remarks>
/// <para>
/// This is asserted against the serialized document rather than the object model, because the
/// failure it exists for lives entirely in serialization. A security requirement is written as
/// the <i>name</i> of a scheme declared in components, and a reference that cannot resolve that
/// name writes an empty object instead. The document stays valid, generation reports nothing, and
/// the only symptom is a Swagger UI that never attaches an Authorization header — the request it
/// builds for a protected route is indistinguishable from an anonymous one.
/// </para>
/// <para>
/// An assertion over the model would have passed throughout: the requirement was there, it simply
/// did not survive being written down.
/// </para>
/// </remarks>
public class OpenApiSecurityTests : IAsyncLifetime
{
    private readonly DevelopmentIdentityTestEnvironment _environment = new();

    private JsonElement _document;

    public async Task InitializeAsync()
    {
        await _environment.InitializeAsync();

        var response = await _environment.Client.GetAsync("/openapi/v1.json");

        response.EnsureSuccessStatusCode();

        _document = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    public Task DisposeAsync() => _environment.DisposeAsync();

    [Fact]
    public void The_bearer_scheme_is_declared_once_in_components()
    {
        var scheme = _document
            .GetProperty("components")
            .GetProperty("securitySchemes")
            .GetProperty("Bearer");

        Assert.Equal("http", scheme.GetProperty("type").GetString());
        Assert.Equal("bearer", scheme.GetProperty("scheme").GetString());
        Assert.Equal("JWT", scheme.GetProperty("bearerFormat").GetString());
    }

    [Theory]
    [InlineData("/api/access-management/hr/groups", "get")]
    [InlineData("/api/access-management/crm/groups", "post")]
    [InlineData("/api/access-management/chat/groups/{groupId}/members/{userId}", "put")]
    [InlineData("/api/access-management/hr/scopes/{assignmentId}", "put")]
    [InlineData("/api/access-management/tikito/scopes/{assignmentId}", "put")]
    [InlineData("/api/platform/organizations/{organizationId}/brands", "post")]
    [InlineData("/api/access-management/organizations", "get")]
    [InlineData("/api/platform/organizations", "get")]
    public void Every_protected_operation_names_the_bearer_scheme(string path, string method)
        => Assert.Equal(["Bearer"], SchemeNames(Operation(path, method)));

    [Fact]
    public void So_does_every_protected_operation_in_the_whole_document()
    {
        // Named individually above so a failure says which route; asserted in bulk here so a
        // route added later cannot be left out of both.
        var unprotected = Operations()
            .Where(entry => !IsKnownAnonymous(entry.Path))
            .Where(entry => !SchemeNames(entry.Operation).SequenceEqual(["Bearer"]))
            .Select(entry => $"{entry.Method.ToUpperInvariant()} {entry.Path}")
            .ToList();

        Assert.Empty(unprotected);

        // And the sweep must actually have swept something: an empty document would pass it.
        Assert.Contains(Operations(), entry => entry.Path.StartsWith("/api/access-management/", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("/authz/decide", "post")]
    [InlineData("/authz/resolve-scope", "post")]
    [InlineData("/dev/users", "get")]
    [InlineData("/dev/token", "post")]
    public void An_anonymous_operation_requires_nothing_and_says_so(string path, string method)
    {
        // Present and empty, not absent. An absent security key means "whatever the document
        // requires", which is a different statement and a weaker one.
        var security = Operation(path, method).GetProperty("security");

        Assert.Equal(JsonValueKind.Array, security.ValueKind);
        Assert.Empty(security.EnumerateArray());
    }

    [Fact]
    public void The_decision_endpoint_documents_the_credential_it_actually_uses()
    {
        // It carries no user identity, so an empty security list is the truth. What restricts it
        // is a service credential, and a reader who cannot see that in the document would read
        // "anonymous" as "open".
        var parameter = Operation("/authz/decide", "post")
            .GetProperty("parameters")
            .EnumerateArray()
            .Single(p => p.GetProperty("name").GetString() == "X-Nebi-Service-Token");

        Assert.Equal("header", parameter.GetProperty("in").GetString());
    }

    // ---- helpers ----------------------------------------------------------------------------

    private static bool IsKnownAnonymous(string path)
        => path is "/authz/decide" or "/authz/resolve-scope" or "/dev/users" or "/dev/token" or "/health/live" or "/health/ready";

    /// <summary>The scheme names an operation requires, in document order.</summary>
    private static string[] SchemeNames(JsonElement operation)
    {
        if (!operation.TryGetProperty("security", out var security))
        {
            return [];
        }

        return
        [
            .. security
                .EnumerateArray()
                .SelectMany(requirement => requirement.EnumerateObject())
                .Select(scheme => scheme.Name)
        ];
    }

    private JsonElement Operation(string path, string method)
        => _document.GetProperty("paths").GetProperty(path).GetProperty(method);

    private IEnumerable<(string Path, string Method, JsonElement Operation)> Operations()
    {
        foreach (var path in _document.GetProperty("paths").EnumerateObject())
        {
            foreach (var method in path.Value.EnumerateObject())
            {
                if (method.Name is "get" or "post" or "put" or "patch" or "delete")
                {
                    yield return (path.Name, method.Name, method.Value);
                }
            }
        }
    }
}
