using System.Net;
using System.Text.Json;

namespace Nebi.Business.IntegrationTests.Clients;

/// <summary>
/// One HTTP answer, kept whole.
/// </summary>
/// <remarks>
/// Status and body are carried together because a scenario almost always asserts both — and
/// because a failure message that says only "expected 204, got 403" is half the story. The raw
/// text is kept so a failing step can print exactly what the API said.
/// </remarks>
public sealed record NebiResponse(HttpStatusCode Status, string Body)
{
    public int StatusCode => (int)Status;

    public bool IsSuccess => (int)Status is >= 200 and < 300;

    public JsonElement Json => JsonDocument.Parse(Body).RootElement.Clone();

    /// <summary>The <c>errorCode</c> extension of an RFC 7807 problem, or null.</summary>
    public string? ErrorCode => Read("errorCode");

    /// <summary>The <c>detail</c> of an RFC 7807 problem, or null.</summary>
    public string? Detail => Read("detail");

    /// <summary>What the API said, trimmed to something readable in an assertion message.</summary>
    public string Describe()
    {
        var body = Body.Length > 400 ? Body[..400] + "…" : Body;

        return $"HTTP {StatusCode}: {(string.IsNullOrWhiteSpace(body) ? "(empty body)" : body)}";
    }

    private string? Read(string property)
    {
        if (string.IsNullOrWhiteSpace(Body))
        {
            return null;
        }

        try
        {
            return Json.TryGetProperty(property, out var value) ? value.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
