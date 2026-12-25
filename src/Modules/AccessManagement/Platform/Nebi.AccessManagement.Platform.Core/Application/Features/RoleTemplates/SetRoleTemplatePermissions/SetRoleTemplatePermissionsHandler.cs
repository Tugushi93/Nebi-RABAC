using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.RoleTemplates;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.RoleTemplates.SetRoleTemplatePermissions;

/// <summary>
/// Replaces a template permission set.
/// </summary>
/// <remarks>
/// Existing organization roles provisioned from this template are deliberately left alone.
/// Propagating would reach across every tenant at once, which is exactly the behaviour the
/// organization-owned role model exists to prevent. Editing a template changes what the
/// <b>next</b> organization is given when the product is enabled for it.
/// </remarks>
public sealed class SetRoleTemplatePermissionsHandler
{
    private readonly PlatformGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public SetRoleTemplatePermissionsHandler(PlatformGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<RoleTemplateResponse> Handle(
        string actorId,
        string templateRoleId,
        SetRoleTemplatePermissionsCommand command,
        string? correlationId)
    {
        ArgumentNullException.ThrowIfNull(command);

        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<RoleTemplateResponse>.From(guard);
        }

        var view = guard.Value!;
        var template = view.FindRoleTemplate(templateRoleId);

        if (template is null)
        {
            return OperationResult<RoleTemplateResponse>.NotFound("RoleTemplate", templateRoleId);
        }

        // Every key is validated against the template own product catalog. Nothing here can mint
        // a key: an unknown or retired one is refused.
        var keys = new List<string>();

        foreach (var key in (command.PermissionKeys ?? []).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var permission = view.FindPermission(key);

            if (permission is null || permission.Status != EntityStatus.Active)
            {
                return OperationResult<RoleTemplateResponse>.Invalid(
                    $"Permission {key} is not an active permission of any product catalog.");
            }

            if (!Identifiers.Same(permission.ProductId, template.ProductId))
            {
                return OperationResult<RoleTemplateResponse>.Invalid(
                    $"Permission {key} belongs to product {permission.ProductId}, " +
                    $"but template {templateRoleId} belongs to product {template.ProductId}.");
            }

            keys.Add(permission.PermissionKey);
        }

        var previous = string.Join(",", view.GetRoleTemplatePermissions(templateRoleId));

        var commit = _store.Commit(
            PlatformGuard.Context(actorId, null, template.ProductId, correlationId),
            draft =>
            {
                draft.RoleTemplatePermissions.RemoveAll(link =>
                    Identifiers.Same(link.TemplateRoleId, templateRoleId));

                draft.RoleTemplatePermissions.AddRange(
                    keys.Select(key => new RoleTemplatePermission(templateRoleId, key)));

                return MutationOutcome.Changed(new AuditEntry(
                    "role-template.permissions.updated",
                    nameof(RoleTemplate),
                    templateRoleId,
                    previous,
                    string.Join(",", keys)));
            });

        return commit.Succeeded
            ? OperationResult<RoleTemplateResponse>.Success(
                new RoleTemplateResponse(templateRoleId, template.ProductId, template.Name, keys))
            : OperationResult<RoleTemplateResponse>.From(commit);
    }
}
