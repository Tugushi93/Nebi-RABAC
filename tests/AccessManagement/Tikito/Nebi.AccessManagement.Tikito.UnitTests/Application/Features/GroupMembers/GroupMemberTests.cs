using EntityStatus = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Tikito.Core.Application.Features.GroupMembers.AddGroupMember;
using Nebi.AccessManagement.Tikito.Core.Application.Features.GroupMembers.GetGroupMembers;
using Nebi.AccessManagement.Tikito.Core.Application.Features.GroupMembers.RemoveGroupMember;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Groups.CreateGroup;
using Nebi.AccessManagement.Tikito.UnitTests.Fixtures;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.Features.Decide;

namespace Nebi.AccessManagement.Tikito.UnitTests.Application.Features.GroupMembers;

/// <summary>
/// Who is in a Tikito group, and how they get in and out.
/// </summary>
/// <remarks>
/// Group membership is the only way a user comes to hold anything, so this is the surface where
/// access is actually given and taken away. Every test here therefore ends in a decision from the
/// real engine, not in a look at the membership table.
/// </remarks>
public class GroupMemberTests
{
    [Fact]
    public void Adding_a_member_grants_what_the_group_holds_on_the_next_decision()
    {
        using var host = new TikitoTestHost();

        // Bidzina is an active member of org-a who is in no Tikito group.
        Assert.False(host.Holds("user-bidzina", "tikito.ticket.list").Allowed);

        Assert.True(host.Handler<AddGroupMemberHandler>().Handle(TikitoTestHost.Context(), "grp-a-tikito-operators", "user-bidzina").Succeeded);

        var granted = host.Holds("user-bidzina", "tikito.ticket.list");
        Assert.True(granted.Allowed);
        Assert.Equal(["assignment-a-tikito-operator"], granted.Via);
    }

    [Fact]
    public void Removing_a_member_revokes_it_on_the_next_decision()
    {
        using var host = new TikitoTestHost();

        Assert.True(host.Holds("user-giorgi", "tikito.ticket.list").Allowed);

        Assert.True(host.Handler<RemoveGroupMemberHandler>().Handle(TikitoTestHost.Context(), "grp-a-tikito-operators", "user-giorgi").Succeeded);

        var revoked = host.Holds("user-giorgi", "tikito.ticket.list");
        Assert.False(revoked.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, revoked.Reason);
        Assert.DoesNotContain("user-giorgi", host.Reader.GetCurrent().GetGroupMembers("grp-a-tikito-operators"));
    }

    [Fact]
    public void Adding_a_member_twice_is_a_conflict_that_changes_nothing()
    {
        using var host = new TikitoTestHost();
        var before = host.Reader.GetCurrent();

        var result = host.Handler<AddGroupMemberHandler>().Handle(TikitoTestHost.Context(), "grp-a-tikito-operators", "user-giorgi");

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Conflict, result.ErrorCode);
        Assert.Same(before, host.Reader.GetCurrent());
    }

    [Fact]
    public void An_unknown_user_cannot_be_added()
    {
        using var host = new TikitoTestHost();

        var result = host.Handler<AddGroupMemberHandler>().Handle(TikitoTestHost.Context(), "grp-a-tikito-operators", "user-nobody");

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.NotFound, result.ErrorCode);
    }

    [Fact]
    public void A_disabled_user_cannot_be_added()
    {
        // Adding a disabled user grants nothing today and leaves a membership that silently
        // becomes live when the account is re-enabled: access nobody reviewed.
        using var host = new TikitoTestHost();

        var result = host.Handler<AddGroupMemberHandler>().Handle(TikitoTestHost.Context(), "grp-a-tikito-operators", "user-ana");

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.ValidationFailed, result.ErrorCode);
        Assert.Contains("Disabled", result.Message);
    }

    [Fact]
    public void A_user_who_is_not_a_member_of_the_organization_cannot_be_added()
    {
        // Mariam belongs to org-b only.
        using var host = new TikitoTestHost();
        var before = host.Reader.GetCurrent().Revision;

        var result = host.Handler<AddGroupMemberHandler>().Handle(TikitoTestHost.Context(), "grp-a-tikito-operators", "user-mariam");

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.ValidationFailed, result.ErrorCode);
        Assert.Contains("no active membership", result.Message);
        Assert.Equal(before, host.Reader.GetCurrent().Revision);
    }

    [Fact]
    public void A_user_whose_membership_is_disabled_cannot_be_added()
    {
        // Levan has a membership row of org-b that is switched off. For an org-b group, that is
        // the same as having none.
        using var host = new TikitoTestHost();

        var result = host.Handler<AddGroupMemberHandler>()
            .Handle(TikitoTestHost.Context("org-b", TikitoTestHost.AccessManagerB), "grp-b-tikito-managers", "user-levan");

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.ValidationFailed, result.ErrorCode);
        Assert.Contains("no active membership", result.Message);
    }

    [Fact]
    public void An_administrator_cannot_add_themselves()
    {
        using var host = new TikitoTestHost();

        var result = host.Handler<AddGroupMemberHandler>().Handle(TikitoTestHost.Context(), "grp-a-tikito-operators", TikitoTestHost.AccessManagerA);

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.Forbidden, result.ErrorCode);
        Assert.DoesNotContain(TikitoTestHost.AccessManagerA, host.Reader.GetCurrent().GetGroupMembers("grp-a-tikito-operators"));
    }

    [Fact]
    public void Removing_someone_who_is_not_a_member_is_not_found()
    {
        using var host = new TikitoTestHost();

        var result = host.Handler<RemoveGroupMemberHandler>().Handle(TikitoTestHost.Context(), "grp-a-tikito-operators", "user-bidzina");

        Assert.False(result.Succeeded);
        Assert.Equal(OperationErrorCodes.NotFound, result.ErrorCode);
    }

    [Fact]
    public void Membership_of_a_group_in_another_product_cannot_be_touched_from_here()
    {
        using var host = new TikitoTestHost();
        var context = TikitoTestHost.Context();

        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<AddGroupMemberHandler>().Handle(context, "grp-a-crm-operators", "user-bidzina").ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<RemoveGroupMemberHandler>().Handle(context, "grp-a-crm-operators", "user-dato").ErrorCode);
        Assert.Equal(OperationErrorCodes.NotFound, host.Handler<GetGroupMembersHandler>().Handle(context, "grp-a-crm-operators").ErrorCode);

        Assert.Contains("user-dato", host.Reader.GetCurrent().GetGroupMembers("grp-a-crm-operators"));
    }

    [Fact]
    public void Members_are_listed_with_their_account_and_membership_status()
    {
        using var host = new TikitoTestHost();

        var members = host.Handler<GetGroupMembersHandler>().Handle(TikitoTestHost.Context(), "grp-a-tikito-operators").Value!;

        var member = Assert.Single(members, candidate => candidate.UserId == "user-giorgi");
        Assert.Equal("Active", member.Status);
        Assert.True(member.ActiveOrganizationMember);
        Assert.NotEmpty(member.DisplayName);
    }

    [Fact]
    public void A_user_can_be_in_several_groups_of_the_product_and_holds_the_union()
    {
        using var host = new TikitoTestHost();
        var context = TikitoTestHost.Context();

        Assert.True(host.Handler<CreateGroupHandler>().Handle(context, new CreateGroupCommand("Second", "grp-second")).Succeeded);
        Assert.True(host.Handler<Nebi.AccessManagement.Tikito.Core.Application.Features.Roles.CreateRole.CreateRoleHandler>()
            .Handle(context, new Nebi.AccessManagement.Tikito.Core.Application.Features.Roles.CreateRole.CreateRoleCommand("Second role", "role-second", ["tikito.report.read"])).Succeeded);
        Assert.True(host.Handler<Nebi.AccessManagement.Tikito.Core.Application.Features.Assignments.CreateAssignment.CreateAssignmentHandler>()
            .Handle(context, "grp-second", new Nebi.AccessManagement.Tikito.Core.Application.Features.Assignments.CreateAssignment.CreateAssignmentCommand("role-second", "assignment-second")).Succeeded);
        Assert.True(host.Handler<AddGroupMemberHandler>().Handle(context, "grp-second", "user-giorgi").Succeeded);

        Assert.True(host.Holds("user-giorgi", "tikito.ticket.list").Allowed);
        Assert.True(host.Decide("user-giorgi", "tikito.report.read").Allowed);

        // Leaving one group takes away only what that group held.
        Assert.True(host.Handler<RemoveGroupMemberHandler>().Handle(context, "grp-a-tikito-operators", "user-giorgi").Succeeded);
        Assert.True(host.Decide("user-giorgi", "tikito.report.read").Allowed);
    }
}
