using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Nebi.Authorization.Proxy.IntegrationTests.Infrastructure;

/// <summary>
/// A test-only authentication scheme.
/// </summary>
/// <remarks>
/// It lives in the test project and is registered only by the test host. The service itself
/// validates real JWT bearer tokens and has no mode that accepts a header as an identity: a
/// stand-in that shipped in the production assembly would be a credential forgery endpoint
/// waiting for a configuration mistake.
/// </remarks>
public sealed class TestAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "Test";
    public const string UserHeader = "X-Test-User";
    public const string OrganizationsHeader = "X-Test-Organizations";

    public TestAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(UserHeader, out var userId) || string.IsNullOrWhiteSpace(userId))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var claims = new List<Claim> { new("sub", userId.ToString()) };

        if (Request.Headers.TryGetValue(OrganizationsHeader, out var organizations))
        {
            claims.AddRange(organizations
                .ToString()
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(organization => new Claim("org", organization)));
        }

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName, "sub", ClaimTypes.Role));

        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }
}
