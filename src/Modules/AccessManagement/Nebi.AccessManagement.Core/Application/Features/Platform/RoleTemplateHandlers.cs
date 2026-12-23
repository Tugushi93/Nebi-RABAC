using Nebi.AccessManagement.Core.Application.Features.Audit.GetAuditHistory;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.PublicContracts;

namespace Nebi.AccessManagement.Core.Application.Features.Platform;

public sealed record SetRoleTemplatePermissionsRequest(IReadOnlyList<string> PermissionKeys);

/// <summary>
/// The global Default Role catalogue. Platform authority only.
/// </summary>
/// <remarks>
/// A template is configuration, not an authorization role: no group can reference one and the
/// engine never reads one. Editing a template changes what the <b>next</b> organization is given
/// when the product is enabled for it, and changes nothing for any organization that already has
/// its own copy — which is the property that keeps a platform-wide edit from silently altering a
/// tenant's effective access.
/// </remarks>
internal sealed class RoleTemplateHandler
{
    private readonly PlatformGuard _guard;
    private readonly IAccessConfigurationStore _store;

    public RoleTemplateHandler(PlatformGuard guard, IAccessConfigurationStore store)
    {
        _guard = guard;
        _store = store;
    }

    public OperationResult<IReadOnlyList<RoleTemplateResponse>> List(string actorId, string? productId)
    {
        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<IReadOnlyList<RoleTemplateResponse>>.From(guard);
        }

        var view = guard.Value!;

        var templates = view.Tables.RoleTemplates
            .Where(template => productId is null ||
                               string.Equals(template.ProductId, productId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(template => template.TemplateRoleId, StringComparer.Ordinal)
            .Select(template => Describe(view, template))
            .ToArray();

        return OperationResult<IReadOnlyList<RoleTemplateResponse>>.Success(templates);
    }

    public OperationResult<RoleTemplateResponse> Get(string actorId, string templateRoleId)
    {
        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<RoleTemplateResponse>.From(guard);
        }

        var view = guard.Value!;
        var template = view.FindRoleTemplate(templateRoleId);

        return template is null
            ? OperationResult<RoleTemplateResponse>.NotFound("RoleTemplate", templateRoleId)
            : OperationResult<RoleTemplateResponse>.Success(Describe(view, template));
    }

    /// <summary>
    /// Replaces a template's permission set.
    /// </summary>
    /// <remarks>
    /// Existing organization roles provisioned from this template are deliberately left alone.
    /// Propagating would reach across every tenant at once, which is exactly the behaviour the
    /// organization-owned role model exists to prevent.
    /// </remarks>
    public OperationResult<RoleTemplateResponse> SetPermissions(
        string actorId,
        string templateRoleId,
        SetRoleTemplatePermissionsRequest request,
        string? correlationId)
    {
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

        // Every key is validated against the template's own product catalog. Nothing here can
        // mint a key: an unknown or retired one is refused.
        var keys = new List<string>();

        foreach (var key in (request.PermissionKeys ?? []).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var permission = view.FindPermission(key);

            if (permission is null || permission.Status != EntityStatus.Active)
            {
                return OperationResult<RoleTemplateResponse>.Invalid(
                    $"Permission {key} is not an active permission of any product catalog.");
            }

            if (!string.Equals(permission.ProductId, template.ProductId, StringComparison.OrdinalIgnoreCase))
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
                    string.Equals(link.TemplateRoleId, templateRoleId, StringComparison.OrdinalIgnoreCase));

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

    private static RoleTemplateResponse Describe(AccessConfigurationView view, RoleTemplate template)
        => new(
            template.TemplateRoleId,
            template.ProductId,
            template.Name,
            [.. view.GetRoleTemplatePermissions(template.TemplateRoleId).OrderBy(key => key, StringComparer.Ordinal)]);
}

/// <summary>
/// The administrative history across every organization. Platform authority only.
/// </summary>
/// <remarks>
/// The organization-scoped <c>/audit/list</c> stays as it is: an organization administrator reads
/// their own organization and nothing else. This is the view that can answer "who changed what,
/// anywhere", including the platform operations that have no acting organization of their own.
/// </remarks>
internal sealed class PlatformAuditHandler
{
    private readonly PlatformGuard _guard;

    public PlatformAuditHandler(PlatformGuard guard) => _guard = guard;

    public OperationResult<IReadOnlyList<AuditRecordResponse>> List(
        string actorId,
        string? organizationId,
        string? productId,
        int? take)
    {
        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<IReadOnlyList<AuditRecordResponse>>.From(guard);
        }

        var view = guard.Value!;

        var records = view.AuditRecords
            .Where(record => organizationId is null ||
                             string.Equals(record.OrganizationId, organizationId, StringComparison.OrdinalIgnoreCase))
            .Where(record => productId is null ||
                             string.Equals(record.ProductId, productId, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(record => record.AuditId, StringComparer.Ordinal)
            .Take(Math.Clamp(take ?? 100, 1, 500))
            .Select(record => new AuditRecordResponse(
                record.AuditId,
                record.ActorId,
                record.ProductId,
                record.OrganizationId,
                record.Action,
                record.EntityType,
                record.EntityId,
                record.TimestampUtc,
                record.CorrelationId,
                record.PreviousValue,
                record.NewValue))
            .ToArray();

        return OperationResult<IReadOnlyList<AuditRecordResponse>>.Success(records);
    }
}
