using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Common.Identity;
using Nebi.Authorization.Configuration;
using Nebi.Authorization.Proxy.UnitTests.TestDoubles;

namespace Nebi.Authorization.Proxy.UnitTests.Authorization;

public class OrganizationContextResolverTests
{
    private const string HeaderName = "X-Nebi-Active-Organization";

    [Fact]
    public void Resolve_accepts_a_selection_the_token_vouches_for()
    {
        var result = Resolve(Options(), selected: "org-b", memberships: ["org-a", "org-b"]);

        Assert.True(result.Succeeded);
        Assert.Equal("org-b", result.OrganizationId);
    }

    [Fact]
    public void Resolve_refuses_an_organization_the_token_does_not_vouch_for()
    {
        // A client-supplied identifier is a selection, never proof of membership.
        var result = Resolve(Options(), selected: "org-z", memberships: ["org-a"]);

        Assert.False(result.Succeeded);
        Assert.Equal(ReasonCodes.OrganizationNotAMember, result.ReasonCode);
    }

    [Fact]
    public void Resolve_does_not_fall_back_to_a_membership_when_the_selection_is_refused()
    {
        var result = Resolve(Options(), selected: "org-z", memberships: ["org-a"]);

        Assert.Null(result.OrganizationId);
    }

    [Fact]
    public void Resolve_infers_a_single_membership_when_nothing_was_selected()
    {
        var result = Resolve(Options(), selected: null, memberships: ["org-a"]);

        Assert.True(result.Succeeded);
        Assert.Equal("org-a", result.OrganizationId);
    }

    [Fact]
    public void Resolve_rejects_an_ambiguous_request()
    {
        var result = Resolve(Options(), selected: null, memberships: ["org-a", "org-b"]);

        Assert.False(result.Succeeded);
        Assert.Equal(ReasonCodes.OrganizationAmbiguous, result.ReasonCode);
    }

    [Fact]
    public void Resolve_rejects_a_principal_with_no_membership_claim()
    {
        var result = Resolve(Options(), selected: null, memberships: []);

        Assert.False(result.Succeeded);
        Assert.Equal(ReasonCodes.OrganizationRequired, result.ReasonCode);
    }

    [Fact]
    public void Resolve_rejects_a_single_membership_when_inference_is_turned_off()
    {
        var options = Options();
        options.InferSingleMembership = false;

        var result = Resolve(options, selected: null, memberships: ["org-a"]);

        Assert.False(result.Succeeded);
        Assert.Equal(ReasonCodes.OrganizationRequired, result.ReasonCode);
    }

    [Fact]
    public void Resolve_ignores_the_header_when_selection_is_turned_off()
    {
        var options = Options();
        options.AllowHeaderSelection = false;

        var result = Resolve(options, selected: "org-b", memberships: ["org-a"]);

        Assert.True(result.Succeeded);
        Assert.Equal("org-a", result.OrganizationId);
    }

    [Fact]
    public void Resolve_rejects_a_repeated_selection_header()
    {
        // Two values are not a selection. Picking either one would be a guess.
        var context = new DefaultHttpContext();
        context.Request.Headers[HeaderName] = new[] { "org-a", "org-b" };

        var resolver = new OrganizationContextResolver(TestData.Options(Options()));
        var result = resolver.Resolve(context, Principal(["org-a", "org-b"]));

        Assert.False(result.Succeeded);
        Assert.Equal(ReasonCodes.OrganizationAmbiguous, result.ReasonCode);
    }

    [Fact]
    public void Resolve_reads_every_configured_membership_claim_type()
    {
        var options = Options();
        options.MembershipClaimTypes = ["org", "organization"];

        var context = new DefaultHttpContext();
        context.Request.Headers[HeaderName] = "org-b";

        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("organization", "org-b")],
            authenticationType: "Test"));

        var result = new OrganizationContextResolver(TestData.Options(options)).Resolve(context, principal);

        Assert.True(result.Succeeded);
        Assert.Equal("org-b", result.OrganizationId);
    }

    private static OrganizationResolutionResult Resolve(
        OrganizationContextOptions options,
        string? selected,
        string[] memberships)
    {
        var context = new DefaultHttpContext();
        if (selected is not null)
        {
            context.Request.Headers[HeaderName] = selected;
        }

        return new OrganizationContextResolver(TestData.Options(options)).Resolve(context, Principal(memberships));
    }

    private static ClaimsPrincipal Principal(string[] memberships)
        => new(new ClaimsIdentity(
            memberships.Select(org => new Claim("org", org)),
            authenticationType: "Test"));

    private static OrganizationContextOptions Options() => new()
    {
        HeaderName = HeaderName,
        MembershipClaimTypes = ["org"],
        AllowHeaderSelection = true,
        InferSingleMembership = true
    };
}
