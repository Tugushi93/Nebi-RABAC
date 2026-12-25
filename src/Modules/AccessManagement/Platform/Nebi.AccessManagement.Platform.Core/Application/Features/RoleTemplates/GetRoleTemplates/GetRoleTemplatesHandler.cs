using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.RoleTemplates;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.RoleTemplates.GetRoleTemplates;

/// <summary>
/// The global Default Role catalogue.
/// </summary>
/// <remarks>
/// A template is configuration, not an authorization role: no group can reference one and the
/// engine never reads one.
/// </remarks>
public sealed class GetRoleTemplatesHandler
{
    private readonly PlatformGuard _guard;

    public GetRoleTemplatesHandler(PlatformGuard guard) => _guard = guard;

    public OperationResult<IReadOnlyList<RoleTemplateResponse>> Handle(string actorId, GetRoleTemplatesQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        var guard = _guard.Require(actorId);
        if (!guard.Succeeded)
        {
            return OperationResult<IReadOnlyList<RoleTemplateResponse>>.From(guard);
        }

        var view = guard.Value!;

        var templates = view.Tables.RoleTemplates
            .Where(template => query.ProductId is null || Identifiers.Same(template.ProductId, query.ProductId))
            .OrderBy(template => template.TemplateRoleId, StringComparer.Ordinal)
            .Select(template => RoleTemplateDescription.Describe(view, template))
            .ToArray();

        return OperationResult<IReadOnlyList<RoleTemplateResponse>>.Success(templates);
    }
}
