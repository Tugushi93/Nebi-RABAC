using Nebi.AccessManagement.Tikito.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.Tikito.Core.Application;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Roles;

namespace Nebi.AccessManagement.Tikito.Core.Application.Features.Roles.DeleteRole;

/// <summary>
/// Deletes a Tikito role that nothing is using.
/// </summary>
/// <remarks>
/// A role still assigned to any group is refused rather than cascaded. Deleting it would silently
/// revoke access for every group holding it, with one request and no sign of how much it took
/// away. Unassigning first makes that visible, one group at a time, and each step is audited. The
/// role permission links are removed with the role, since they have no meaning without it.
/// </remarks>
public sealed class DeleteRoleHandler
{
    private readonly AccessContextGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public DeleteRoleHandler(AccessContextGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult Handle(TikitoRequestContext context, string roleId)
    {
        ArgumentNullException.ThrowIfNull(context);

        var guard = _guard.Require(context, AdministrativePermissions.RoleManage);
        if (!guard.Succeeded)
        {
            return guard;
        }

        var view = guard.Value!;
        var role = view.FindRole(roleId);

        if (role is null || !RoleOwnership.BelongsTo(role, context))
        {
            return OperationResult.NotFound("Role", roleId);
        }

        // A Default role was provisioned from a Tikito template when the product was enabled for
        // this organization. Its permissions are the organization to customise; the role itself
        // is not theirs to remove, because re-enabling the product would put it back and any
        // group still expecting it would have been broken in the meantime.
        if (role.RoleType == RoleType.Default)
        {
            return OperationResult.Conflict(
                $"Role {roleId} is a Default role provisioned from template '{role.TemplateRoleId}' and " +
                "cannot be deleted. Customise its permissions instead.");
        }

        // Only groups of this role own organization can hold it, which the validator enforces, so
        // naming them here cannot disclose another tenant configuration.
        var assignedTo = view.GetAssignmentsOfRole(roleId).Select(assignment => assignment.GroupId).ToArray();
        if (assignedTo.Length > 0)
        {
            return OperationResult.Conflict(
                $"Role {roleId} is still assigned to {assignedTo.Length} group(s): " +
                string.Join(", ", assignedTo) + ". Remove the assignments first.");
        }

        return _store.Commit(context.ToCommitContext(), draft =>
        {
            draft.RolePermissions.RemoveAll(link => Identifiers.Same(link.RoleId, roleId));
            draft.Roles.RemoveAll(candidate => Identifiers.Same(candidate.RoleId, roleId));

            return MutationOutcome.Changed(new AuditEntry(
                "role.deleted", nameof(Role), roleId, PreviousValue: role.Name));
        });
    }
}
