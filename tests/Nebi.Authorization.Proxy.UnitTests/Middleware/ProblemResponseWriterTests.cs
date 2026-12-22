using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http;
using Nebi.Authorization.Common.Errors;

namespace Nebi.Authorization.Proxy.UnitTests.Middleware;

public class ProblemResponseWriterTests
{
    [Theory]
    [InlineData(ReasonCodes.Unauthenticated, 401)]
    [InlineData(ReasonCodes.UserIdentifierMissing, 401)]
    [InlineData(ReasonCodes.RouteNotFound, 404)]
    [InlineData(ReasonCodes.ProductUnknown, 404)]
    [InlineData(ReasonCodes.ProductDisabled, 404)]
    [InlineData(ReasonCodes.OrganizationRequired, 400)]
    [InlineData(ReasonCodes.OrganizationAmbiguous, 400)]
    [InlineData(ReasonCodes.ResourceTargetMissing, 400)]
    [InlineData(ReasonCodes.OrganizationNotAMember, 403)]
    [InlineData(ReasonCodes.PermissionMetadataMissing, 403)]
    [InlineData(ReasonCodes.NoGrant, 403)]
    [InlineData(ReasonCodes.TargetOutsideScope, 403)]
    [InlineData(ReasonCodes.AuthorizationServiceUnavailable, 503)]
    [InlineData(ReasonCodes.AuthorizationServiceTimeout, 503)]
    [InlineData(ReasonCodes.AuthorizationServiceInvalidResponse, 503)]
    [InlineData(ReasonCodes.InternalError, 500)]
    public void GetStatusCode_maps_each_reason_code(string reasonCode, int expected)
        => Assert.Equal(expected, ProblemResponseWriter.GetStatusCode(reasonCode));

    [Fact]
    public void GetStatusCode_fails_closed_for_an_unmapped_reason_code()
        => Assert.Equal(403, ProblemResponseWriter.GetStatusCode("something_nobody_mapped"));

    [Fact]
    public async Task WriteAsync_writes_the_error_contract()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await ProblemResponseWriter.WriteAsync(context, ReasonCodes.NoGrant);

        Assert.Equal(403, context.Response.StatusCode);
        Assert.StartsWith("application/problem+json", context.Response.ContentType);

        var body = await ReadBody(context);
        Assert.Contains("\"reasonCode\":\"no_grant\"", body);
        Assert.Contains("\"status\":403", body);
    }

    [Fact]
    public async Task WriteAsync_does_not_disclose_which_permission_or_product_was_involved()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.Request.Path = "/hr/employees/4711";

        await ProblemResponseWriter.WriteAsync(context, ReasonCodes.TargetOutsideScope);

        var body = await ReadBody(context);
        Assert.DoesNotContain("4711", body);
        Assert.DoesNotContain("employees", body);
    }

    [Fact]
    public async Task WriteAsync_does_nothing_once_the_response_has_started()
    {
        // After forwarding begins there is nothing left to rewrite.
        var context = new DefaultHttpContext();
        context.Features.Set<IHttpResponseFeature>(new StartedResponseFeature());

        await ProblemResponseWriter.WriteAsync(context, ReasonCodes.NoGrant);

        Assert.Equal(200, context.Response.StatusCode);
    }

    private static async Task<string> ReadBody(HttpContext context)
    {
        context.Response.Body.Seek(0, SeekOrigin.Begin);
        return await new StreamReader(context.Response.Body).ReadToEndAsync();
    }

    private sealed class StartedResponseFeature : IHttpResponseFeature
    {
        public Stream Body { get; set; } = Stream.Null;

        public bool HasStarted => true;

        public IHeaderDictionary Headers { get; set; } = new HeaderDictionary();

        public string? ReasonPhrase { get; set; }

        public int StatusCode { get; set; } = 200;

        public void OnCompleted(Func<object, Task> callback, object state)
        {
        }

        public void OnStarting(Func<object, Task> callback, object state)
        {
        }
    }
}
