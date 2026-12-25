using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.UnitTests.Builders;
using AmEntities = Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.Authorization.UnitTests.Matrix;

/// <summary>
/// <c>hr.vacation.approve</c> (Person dimension): the twenty cases of the requirement plus the
/// self-approval observation. The engine answers one question — does the actor hold the key over
/// this employee — and nothing about vacation workflow.
/// </summary>
/// <remarks>
/// Controlled data: org-a with Finance {Accounting, Payroll} and Engineering {Backend, Frontend},
/// one unit group and one subtree group per unit, two employees per leaf. Manager A reaches the
/// Finance subtree, Manager B the Engineering subtree, Manager C both, Approver D one named
/// employee, and User E holds no approval key at all.
/// </remarks>
public class VacationApprovalTests
{
    private const string OrgA = "org-a";
    private const string OrgB = "org-b";
    private const string Hr = "hr";
    private const string Approve = "hr.vacation.approve";
    private const string ProfileRead = "hr.profile.read";
    private const string ManagerA = "manager-a";
    private const string ManagerB = "manager-b";
    private const string ManagerC = "manager-c";
    private const string ApproverD = "approver-d";
    private const string UserE = "user-e";
    private const string Accounting1 = "emp-accounting-1";
    private const string Accounting2 = "emp-accounting-2";
    private const string Payroll1 = "emp-payroll-1";
    private const string Backend1 = "emp-backend-1";
    private const string Frontend1 = "emp-frontend-1";
    private const string FinanceHead = "emp-finance-head";   // linked to Manager A: the self-approval case
    private const string OtherOrg = "emp-b-1";

    private static AccessConfigurationBuilder Data() => new AccessConfigurationBuilder()
        .Organization(OrgA).Organization(OrgB)
        .User(ManagerA).Member(ManagerA, OrgA)
        .User(ManagerB).Member(ManagerB, OrgA)
        .User(ManagerC).Member(ManagerC, OrgA)
        .User(ApproverD).Member(ApproverD, OrgA)
        .User(UserE).Member(UserE, OrgA)
        .Product(Hr, mode: AmEntities.AuthorizationMode.ScopedRbac).Enable(OrgA, Hr).Enable(OrgB, Hr)
        .Permission(Approve, Hr, AmEntities.ScopeDimension.Person)
        .Permission(ProfileRead, Hr)
        .Department("dept-finance", OrgA).Department("dept-accounting", OrgA).Department("dept-payroll", OrgA)
        .Department("dept-engineering", OrgA).Department("dept-backend", OrgA).Department("dept-frontend", OrgA)
        .Department("dept-b", OrgB)
        .Employee(FinanceHead, OrgA, "dept-finance", ManagerA)
        .Employee(Accounting1, OrgA, "dept-accounting").Employee(Accounting2, OrgA, "dept-accounting")
        .Employee(Payroll1, OrgA, "dept-payroll")
        .Employee(Backend1, OrgA, "dept-backend").Employee(Frontend1, OrgA, "dept-frontend")
        .Employee(OtherOrg, OrgB, "dept-b")
        .DirectoryGroup("dg-finance", OrgA, AmEntities.DirectoryGroupKind.OrganizationalUnit, FinanceHead)
        .DirectoryGroup("dg-finance-tree", OrgA, AmEntities.DirectoryGroupKind.OrganizationalUnitWithDescendants, FinanceHead, Accounting1, Accounting2, Payroll1)
        .DirectoryGroup("dg-engineering-tree", OrgA, AmEntities.DirectoryGroupKind.OrganizationalUnitWithDescendants, Backend1, Frontend1)
        .Role("role-approver", OrgA, Hr, Approve, ProfileRead)
        .Role("role-profile-only", OrgA, Hr, ProfileRead)
        .Group("grp-a", OrgA, Hr, ManagerA)
        .Group("grp-b", OrgA, Hr, ManagerB)
        .Group("grp-c", OrgA, Hr, ManagerC)
        .Group("grp-d", OrgA, Hr, ApproverD)
        .Group("grp-e", OrgA, Hr, UserE)
        .Assign("asg-a", "grp-a", "role-approver", (ScopeKind.DirectoryGroup, "dg-finance-tree"))
        .Assign("asg-b", "grp-b", "role-approver", (ScopeKind.DirectoryGroup, "dg-engineering-tree"))
        .Assign("asg-c", "grp-c", "role-approver", (ScopeKind.DirectoryGroup, "dg-finance-tree"), (ScopeKind.DirectoryGroup, "dg-engineering-tree"))
        .Assign("asg-d", "grp-d", "role-approver", (ScopeKind.Person, Accounting1))
        .Assign("asg-e", "grp-e", "role-profile-only", (ScopeKind.DirectoryGroup, "dg-finance-tree"));

    private static AuthorizationDecisionResult Approval(IAuthorizationDecisionService engine, string user, string employee, string organizationId = OrgA)
        => engine.Person(user, organizationId, Hr, Approve, employee);

    [Fact]
    public void Case_01_Manager_A_approves_for_a_Finance_employee()
        => Assert.Equal(["asg-a"], Approval(Data().Engine(), ManagerA, Payroll1).Via);

    [Fact]
    public void Case_02_Manager_A_cannot_approve_for_an_Engineering_employee()
        => Assert.Equal(DecisionReasonCodes.TargetOutsideScope, Approval(Data().Engine(), ManagerA, Backend1).Reason);

    [Fact]
    public void Case_03_Manager_B_approves_for_Engineering()
        => Assert.True(Approval(Data().Engine(), ManagerB, Frontend1).Allowed);

    [Fact]
    public void Case_04_Manager_B_cannot_approve_for_Finance()
        => Assert.Equal(DecisionReasonCodes.TargetOutsideScope, Approval(Data().Engine(), ManagerB, Accounting2).Reason);

    [Fact]
    public void Case_05_Manager_C_approves_within_both_units()
    {
        var engine = Data().Engine();
        Assert.True(Approval(engine, ManagerC, Accounting1).Allowed);
        Assert.True(Approval(engine, ManagerC, Backend1).Allowed);
    }

    [Fact]
    public void Case_06_Manager_C_cannot_approve_outside_both_units()
    {
        var engine = Data().Department("dept-sales", OrgA).Employee("emp-sales-1", OrgA, "dept-sales").Engine();
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, Approval(engine, ManagerC, "emp-sales-1").Reason);
    }

    [Fact]
    public void Case_07_An_explicit_Person_reach_reaches_only_the_selected_employee()
    {
        var engine = Data().Engine();
        Assert.True(Approval(engine, ApproverD, Accounting1).Allowed);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, Approval(engine, ApproverD, Accounting2).Reason);
    }

    [Fact]
    public void Case_08_The_approval_permission_without_a_scope_is_denied()
    {
        var engine = Data().RemoveScopes("asg-a").Engine();
        var result = Approval(engine, ManagerA, Payroll1);
        Assert.Equal(DecisionReasonCodes.NoScopeRow, result.Reason);
        Assert.Equal(["asg-a"], result.Via);
    }

    [Fact]
    public void Case_09_A_scope_without_the_approval_permission_is_denied()
    {
        var result = Approval(Data().Engine(), UserE, Payroll1);
        Assert.Equal(DecisionReasonCodes.NoGrant, result.Reason);
        Assert.Empty(result.Via);
    }

    [Fact]
    public void Case_10_A_missing_employee_target_is_denied()
        => Assert.Equal(DecisionReasonCodes.TargetMissing, Data().Engine().Decide(ManagerA, OrgA, Hr, Approve).Reason);

    [Fact]
    public void Case_11_An_unknown_employee_target_is_denied()
        => Assert.Equal(DecisionReasonCodes.TargetMissing, Approval(Data().Engine(), ManagerA, "emp-nobody").Reason);

    [Fact]
    public void Case_12_An_employee_of_another_organization_is_denied()
        => Assert.Equal(DecisionReasonCodes.TargetOutsideScope, Approval(Data().Engine(), ManagerA, OtherOrg).Reason);

    [Fact]
    public void Case_13_A_disabled_manager_is_denied()
        => Assert.Equal(DecisionReasonCodes.UserDisabled, Approval(Data().SetUserStatus(ManagerA, active: false).Engine(), ManagerA, Payroll1).Reason);

    [Fact]
    public void Case_14_A_disabled_organization_membership_is_denied()
        => Assert.Equal(DecisionReasonCodes.OrganizationNotAMember, Approval(Data().SetMembership(ManagerA, OrgA, active: false).Engine(), ManagerA, Payroll1).Reason);

    [Fact]
    public void Case_15_A_disabled_HR_product_is_denied()
        => Assert.Equal(DecisionReasonCodes.ProductNotEnabledForOrganization, Approval(Data().SetEnablement(OrgA, Hr, active: false).Engine(), ManagerA, Payroll1).Reason);

    [Fact]
    public void Case_16_Removing_the_approval_permission_revokes_access()
        => Assert.Equal(DecisionReasonCodes.NoGrant, Approval(Data().RemoveRolePermission("role-approver", Approve).Engine(), ManagerA, Payroll1).Reason);

    [Fact]
    public void Case_17_Removing_the_scope_revokes_access()
        => Assert.Equal(DecisionReasonCodes.NoScopeRow, Approval(Data().RemoveScope("asg-a", ScopeKind.DirectoryGroup, "dg-finance-tree").Engine(), ManagerA, Payroll1).Reason);

    [Fact]
    public void Case_18_Removing_the_group_membership_revokes_access()
        => Assert.Equal(DecisionReasonCodes.NoGrant, Approval(Data().RemoveGroupMember("grp-a", ManagerA).Engine(), ManagerA, Payroll1).Reason);

    [Fact]
    public void Case_19_Moving_an_employee_out_of_the_prepared_group_revokes_access_without_touching_the_assignment()
    {
        var engine = Data().RemoveDirectoryGroupMember("dg-finance-tree", Payroll1).Engine();
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, Approval(engine, ManagerA, Payroll1).Reason);
        Assert.True(Approval(engine, ManagerA, Accounting1).Allowed);
    }

    [Fact]
    public void Case_20_Several_assignments_keep_the_same_assignment_invariant()
    {
        // Manager A gains a second assignment carrying only profile.read with an Engineering reach.
        // The Engineering reach must not make the approval key reach Engineering.
        var engine = Data()
            .Group("grp-a-2", OrgA, Hr, ManagerA)
            .Assign("asg-a-2", "grp-a-2", "role-profile-only", (ScopeKind.DirectoryGroup, "dg-engineering-tree"))
            .Engine();

        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, Approval(engine, ManagerA, Backend1).Reason);
        Assert.Equal(["asg-a"], Approval(engine, ManagerA, Backend1).Via);
        Assert.True(Approval(engine, ManagerA, Payroll1).Allowed);
    }

    // ---- self approval: observed behaviour, reported, not changed ---------------------------------

    [Fact]
    public void Self_approval_is_allowed_by_the_engine_when_the_manager_is_inside_their_own_reach()
    {
        // Manager A's own employee record (emp-finance-head) is in the Finance subtree the manager
        // reaches. The engine answers the authorization question only — the actor holds the key over
        // this employee — so it allows. Whether an employee may approve their own vacation is an HR
        // business policy the HR product has to enforce; see 09_Remaining_Defects_And_Decisions.
        var engine = Data().Engine();

        var result = Approval(engine, ManagerA, FinanceHead);

        Assert.True(result.Allowed);
        Assert.Equal(["asg-a"], result.Via);
        // The collection view says the same: the manager's own record is inside the reach.
        var listing = engine.ResolveScope(new ScopeResolutionInput { UserId = ManagerA, OrganizationId = OrgA, ProductId = Hr, PermissionKey = Approve });
        Assert.Contains("dg-finance-tree", listing.Scope!.DirectoryGroupIds);
    }

    [Fact]
    public void Self_approval_is_not_allowed_when_the_managers_own_record_is_outside_their_reach()
    {
        // Manager B reaches Engineering only; their own record, if any, is not there.
        var engine = Data().Employee("emp-manager-b", OrgA, "dept-finance", ManagerB).Engine();

        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, Approval(engine, ManagerB, "emp-manager-b").Reason);
    }
}
