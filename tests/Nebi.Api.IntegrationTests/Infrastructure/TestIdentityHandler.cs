using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Nebi.Api.IntegrationTests.Infrastructure;

/// <summary>
/// A test-only authentication scheme, used by both hosts in these tests.
/// </summary>
/// <remarks>
/// It lives in the test project. Both services validate real JWT bearer tokens and neither has a
/// mode that accepts a header as an identity; a stand-in that shipped in a production assembly
/// would be a credential forgery endpoint waiting for a configuration mistake.
/// </remarks>
public sealed class TestIdentityHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "Test";
    public const string UserHeader = "X-Test-User";
    public const string OrganizationsHeader = "X-Test-Organizations";
    public const string ProductHeader = "X-Test-Product";

    /// <summary>The application context an administrative session names; a product token names its product.</summary>
    public const string AccessManagementProduct = "access-management";

    public TestIdentityHandler(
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

        // The session's application context. Absent means an administrative session, which is
        // what nearly every test opens; a test proving that a product token is refused sets it.
        claims.Add(new Claim(
            "productId",
            Request.Headers.TryGetValue(ProductHeader, out var product) && !string.IsNullOrWhiteSpace(product)
                ? product.ToString()
                : AccessManagementProduct));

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
