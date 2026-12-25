using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.UnitTests.Builders;
using static Nebi.Authorization.UnitTests.Builders.Scenarios;

namespace Nebi.Authorization.UnitTests.Matrix;

/// <summary>
/// The scope × target decision table, exhaustively, for every scope kind.
/// </summary>
/// <remarks>
/// <para>
/// Permission: Present (carried by the assignment) or Missing (carried by nobody). Scope: a
/// reach that Matches the target, one that puts the target Outside, no row at all (Missing), or
/// a row of the WrongDimension. Target: Valid, Missing, Unknown, or in the WrongOrganization.
/// 2 × 4 × 4 = 32 combinations per kind, 6 kinds, 192 executed cases; none are excluded because
/// every one is a configuration the store holds and a question a gateway can ask.
/// </para>
/// <para>
/// Expected outcomes are the documented ones: the permission must be held before any reach is
/// consulted; a scope-bearing key needs a resolvable target; a target of another organization is
/// out of reach whatever the rows say; and with no row of the dimension the refusal is
/// <c>no_scope_row</c>, otherwise <c>target_outside_scope</c>.
/// </para>
/// </remarks>
public class ScopeTargetMatrixTests
{
    public enum PermissionState { Present, Missing }

    public enum ScopeState { Matching, Outside, Missing, WrongDimension }

    public enum TargetState { Valid, Missing, Unknown, WrongOrganization }

    public static TheoryData<ScopeKind, PermissionState, ScopeState, TargetState> Cases
    {
        get
        {
            var data = new TheoryData<ScopeKind, PermissionState, ScopeState, TargetState>();

            foreach (var kind in Enum.GetValues<ScopeKind>())
            foreach (var permission in Enum.GetValues<PermissionState>())
            foreach (var scope in Enum.GetValues<ScopeState>())
            foreach (var target in Enum.GetValues<TargetState>())
            {
                data.Add(kind, permission, scope, target);
            }

            return data;
        }
    }

    [Fact]
    public void The_matrix_is_the_size_it_claims_to_be()
        => Assert.Equal(6 * 2 * 4 * 4, Cases.Count);

    /// <summary>The documented outcome, written as a rule.</summary>
    public static string Expected(PermissionState permission, ScopeState scope, TargetState target)
    {
        if (permission == PermissionState.Missing) return DecisionReasonCodes.NoGrant;
        if (target is TargetState.Missing or TargetState.Unknown) return DecisionReasonCodes.TargetMissing;
        if (target == TargetState.WrongOrganization) return DecisionReasonCodes.TargetOutsideScope;
        return scope switch
        {
            ScopeState.Matching => DecisionReasonCodes.Allowed,
            ScopeState.Outside => DecisionReasonCodes.TargetOutsideScope,
            _ => DecisionReasonCodes.NoScopeRow
        };
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Every_scope_and_target_combination_is_decided_as_documented(
        ScopeKind kind, PermissionState permission, ScopeState scope, TargetState target)
    {
        var dimension = ScopeKinds.DimensionOf(kind);
        var permissionKey = dimension == ScopeDimension.Person ? EmployeeUpdate : BrandReportRead;
        var role = dimension == ScopeDimension.Person ? "role-a-updater" : "role-a-brand";

        var builder = HrScenario().Group("grp-a-other", OrgA, Hr, Manager);

        if (permission == PermissionState.Present)
        {
            builder.Assign("asg", "grp-a-managers", role);

            foreach (var row in Rows(kind, scope))
            {
                builder.Scope("asg", row.Kind, row.Value);
            }
        }
        else
        {
            // The manager holds a different role, with the same reach, so that "no grant" is
            // decided with a reach present on an assignment that does not carry the key.
            var other = dimension == ScopeDimension.Person ? "role-a-brand" : "role-a-updater";
            builder.Assign("asg-other", "grp-a-other", other);

            foreach (var row in Rows(kind, ScopeState.Matching))
            {
                builder.Scope("asg-other", row.Kind, row.Value);
            }
        }

        // Self reaches the caller's record: for that kind the valid target is the record linked
        // to the asker, and the asker is the self user, who is put in the group for the purpose.
        var asker = kind == ScopeKind.Self ? Self : Manager;
        if (kind == ScopeKind.Self)
        {
            builder.GroupMember("grp-a-managers", Self).GroupMember("grp-a-other", Self);
        }

        var targetId = TargetFor(kind, target);
        var result = builder.Engine().Decide(asker, OrgA, Hr, permissionKey, dimension.ToString(), targetId);

        var expected = Expected(permission, scope, target);
        Assert.Equal(expected, result.Reason);
        Assert.Equal(expected == DecisionReasonCodes.Allowed, result.Allowed);
        Assert.Equal(permission == PermissionState.Present ? ["asg"] : [], result.Via);
    }

    /// <summary>The rows a scope state means for one kind.</summary>
    private static IEnumerable<(ScopeKind Kind, string? Value)> Rows(ScopeKind kind, ScopeState scope) => (kind, scope) switch
    {
        (_, ScopeState.Missing) => [],

        (ScopeKind.Person, ScopeState.Matching) => [PersonRow(Finance1)],
        (ScopeKind.Person, ScopeState.Outside) => [PersonRow(Finance2)],
        (ScopeKind.DirectoryGroup, ScopeState.Matching) => [GroupRow(DgFinance)],
        (ScopeKind.DirectoryGroup, ScopeState.Outside) => [GroupRow(DgEngineering)],
        (ScopeKind.EveryoneInOrganization, ScopeState.Matching) => [Everyone],
        // Everyone cannot put an employee of this organization outside; the closest "outside" is
        // a named reach that does not contain the target.
        (ScopeKind.EveryoneInOrganization, ScopeState.Outside) => [PersonRow(Sales1)],
        (ScopeKind.Self, ScopeState.Matching) => [SelfRow],
        (ScopeKind.Self, ScopeState.Outside) => [PersonRow(Sales1)],
        (ScopeKind.Brand, ScopeState.Matching) => [BrandRow(BrandA1)],
        (ScopeKind.Brand, ScopeState.Outside) => [BrandRow(BrandA2)],
        (ScopeKind.AllBrandsOfOrganization, ScopeState.Matching) => [AllBrands],
        (ScopeKind.AllBrandsOfOrganization, ScopeState.Outside) => [BrandRow(BrandA2)],

        // A row of the other dimension, which is never a reach for this permission.
        (_, ScopeState.WrongDimension) => ScopeKinds.DimensionOf(kind) == ScopeDimension.Person ? [BrandRow(BrandA1)] : [PersonRow(Finance1)],

        _ => throw new ArgumentOutOfRangeException(nameof(scope))
    };

    private static string? TargetFor(ScopeKind kind, TargetState target)
    {
        var dimension = ScopeKinds.DimensionOf(kind);

        return (dimension, target) switch
        {
            (_, TargetState.Missing) => null,
            (_, TargetState.Unknown) => "nothing-by-this-name",
            (ScopeDimension.Person, TargetState.Valid) => kind == ScopeKind.Self ? SelfRecord : Finance1,
            (ScopeDimension.Person, TargetState.WrongOrganization) => FinanceB,
            (ScopeDimension.Brand, TargetState.Valid) => BrandA1,
            (ScopeDimension.Brand, TargetState.WrongOrganization) => BrandB1,
            _ => throw new ArgumentOutOfRangeException(nameof(target))
        };
    }
}
