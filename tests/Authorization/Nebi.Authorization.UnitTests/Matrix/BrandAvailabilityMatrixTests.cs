using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.UnitTests.Builders;
using static Nebi.Authorization.UnitTests.Builders.Scenarios;

namespace Nebi.Authorization.UnitTests.Matrix;

/// <summary>
/// The combinatorial matrix of brand availability (requirement 20): brand status × availability to
/// the product × the reach configured, each cell checked against the decision, the collection
/// resolution and the administrative summary at once.
/// </summary>
/// <remarks>
/// <para>
/// Dimensions: the brand is <b>Active</b> or <b>Disabled</b>; it is <b>Available</b> to the product
/// (an active availability row), <b>Withdrawn</b> (the row exists and is off) or <b>NeverGiven</b>
/// (no row); the carrying assignment has a <b>Named</b> row for it, the <b>AllBrands</b> wildcard, or
/// <b>None</b>. 2 × 3 × 3 = 18 cells, all enumerated. A second, available brand (Brand 2) is kept
/// in the organization throughout so that the wildcard always has something to stand for, and the
/// matrix shows that the other brand's state never changes the answer for Brand 2.
/// </para>
/// <para>
/// Excluded on purpose, because they are decided before availability and are covered by the
/// context-gate matrix and the brand-scope tests: a disabled user, membership, organization or
/// product; a brand of another organization (outside scope, never unavailable); an unknown brand
/// (missing target); a key of another product (mismatch).
/// </para>
/// </remarks>
public class BrandAvailabilityMatrixTests
{
    public enum Availability { Available, Withdrawn, NeverGiven }

    public enum Reach { Named, AllBrands, None }

    public static TheoryData<bool, Availability, Reach> Cells()
    {
        var data = new TheoryData<bool, Availability, Reach>();
        foreach (var active in new[] { true, false })
        {
            foreach (var availability in Enum.GetValues<Availability>())
            {
                foreach (var reach in Enum.GetValues<Reach>())
                {
                    data.Add(active, availability, reach);
                }
            }
        }

        return data;
    }

    private static AccessConfigurationBuilder Cell(bool active, Availability availability, Reach reach)
    {
        var builder = new AccessConfigurationBuilder()
            .Organization(OrgA)
            .User(Merchant).Member(Merchant, OrgA)
            .Product(Tikito, mode: Nebi.AccessManagement.MockData.Domain.Entities.AuthorizationMode.ScopedRbac).Enable(OrgA, Tikito)
            .Permission(TikitoRead, Tikito, Nebi.AccessManagement.MockData.Domain.Entities.ScopeDimension.Brand)
            .Brand(Brand2, OrgA, Tikito)
            .Role("role-reader", OrgA, Tikito, TikitoRead)
            .Group("grp-readers", OrgA, Tikito, Merchant);

        switch (availability)
        {
            case Availability.Available:
                builder.Brand(Brand1, OrgA, active, Tikito);
                break;
            case Availability.Withdrawn:
                builder.Brand(Brand1, OrgA, active, Tikito).BrandInProduct(Brand1, Tikito, active: false);
                break;
            case Availability.NeverGiven:
                builder.Brand(Brand1, OrgA, active);
                break;
        }

        return reach switch
        {
            Reach.Named => builder.Assign("asg", "grp-readers", "role-reader", BrandRow(Brand1)),
            Reach.AllBrands => builder.Assign("asg", "grp-readers", "role-reader", AllBrands),
            _ => builder.Assign("asg", "grp-readers", "role-reader")
        };
    }

    [Fact]
    public void The_matrix_is_the_size_it_claims_to_be() => Assert.Equal(18, Cells().Count());

    [Theory]
    [MemberData(nameof(Cells))]
    public void Every_cell_is_decided_resolved_and_summarised_consistently(bool active, Availability availability, Reach reach)
    {
        var engine = Cell(active, availability, reach).Engine();
        var usable = active && availability == Availability.Available;

        // The decision on Brand 1. Availability is checked before any row, so an unavailable brand is
        // "unavailable" even with no reach configured at all.
        var expectedDecision = (usable, reach) switch
        {
            (false, _) => DecisionReasonCodes.TargetUnavailable,
            (true, Reach.None) => DecisionReasonCodes.NoScopeRow,
            _ => DecisionReasonCodes.Allowed
        };
        Assert.Equal(expectedDecision, engine.Brand(Merchant, OrgA, Tikito, TikitoRead, Brand1).Reason);

        // The collection resolution.
        var listing = engine.ResolveScope(new ScopeResolutionInput { UserId = Merchant, OrganizationId = OrgA, ProductId = Tikito, PermissionKey = TikitoRead });
        switch (reach)
        {
            case Reach.None:
                Assert.False(listing.Allowed);
                Assert.Equal(DecisionReasonCodes.NoScopeRow, listing.Reason);
                break;
            case Reach.Named:
                Assert.True(listing.Allowed);
                Assert.Equal(ResolvedScopeKinds.Restricted, listing.Scope!.Kind);
                Assert.Equal(usable ? [Brand1] : [], listing.Scope.BrandIds);
                break;
            case Reach.AllBrands:
                Assert.True(listing.Allowed);
                Assert.Equal(ResolvedScopeKinds.Unrestricted, listing.Scope!.Kind);
                Assert.Equal(usable ? [Brand1, Brand2] : [Brand2], listing.Scope.BrandIds);
                break;
        }

        // The summary. Named over an unusable brand is "unavailable"; no row is "no scope row"; the
        // wildcard is effective because Brand 2 is always there.
        var summary = engine.GetEffectivePermissions(new EffectivePermissionsInput { UserId = Merchant, OrganizationId = OrgA, ProductId = Tikito });
        Assert.Equal([TikitoRead], summary.ConfiguredPermissions);
        var expectedIneffective = (usable, reach) switch
        {
            (_, Reach.AllBrands) => null,
            (true, Reach.Named) => null,
            (false, Reach.Named) => DecisionReasonCodes.TargetUnavailable,
            _ => DecisionReasonCodes.NoScopeRow
        };
        if (expectedIneffective is null)
        {
            Assert.Equal([TikitoRead], summary.EffectivePermissions);
        }
        else
        {
            Assert.Empty(summary.EffectivePermissions);
            Assert.Equal(expectedIneffective, Assert.Single(summary.IneffectivePermissions).Reason);
        }

        // Brand 2 is never affected by the state of Brand 1.
        var brand2 = engine.Brand(Merchant, OrgA, Tikito, TikitoRead, Brand2).Reason;
        Assert.Equal(reach == Reach.AllBrands ? DecisionReasonCodes.Allowed : reach == Reach.Named ? DecisionReasonCodes.TargetOutsideScope : DecisionReasonCodes.NoScopeRow, brand2);

        // And the three answers agree: effective ⇔ at least one brand is allowed ⇔ the listing is non-empty.
        var anyAllowed = engine.Brand(Merchant, OrgA, Tikito, TikitoRead, Brand1).Allowed || engine.Brand(Merchant, OrgA, Tikito, TikitoRead, Brand2).Allowed;
        Assert.Equal(anyAllowed, summary.EffectivePermissions.Count == 1);
        Assert.Equal(anyAllowed, listing.Scope is { BrandIds.Count: > 0 });
    }
}
