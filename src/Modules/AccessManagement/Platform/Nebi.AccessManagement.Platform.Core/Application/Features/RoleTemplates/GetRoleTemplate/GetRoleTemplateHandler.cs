using Nebi.AccessManagement.Platform.Core.Application.Abstractions;
using Nebi.AccessManagement.Core.Application;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.Domain.Services;
using Nebi.AccessManagement.Core.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.RoleTemplates;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.RoleTemplates.GetRoleTemplate;

/// <summary>One Default Role template with the permission keys it carries.</summary>
public sealed class GetRoleTemplateHandler
{
    private readonly PlatformGuard _guard;

    public GetRoleTemplateHandler(PlatformGuard guard) => _guard = guard;

    public OperationResult<RoleTemplateResponse> Handle(string actorId, string templateRoleId)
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
            : OperationResult<RoleTemplateResponse>.Success(RoleTemplateDescription.Describe(view, template));
    }
}
