using Nebi.AccessManagement.Core.Application;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.Domain.Ports;
using Nebi.AccessManagement.Core.Domain.Services;
using Nebi.AccessManagement.Core.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.RoleTemplates;

namespace Nebi.AccessManagement.Platform.Core.Application.Abstractions;

internal static class RoleTemplateDescription
{
    public static RoleTemplateResponse Describe(AccessConfigurationView view, RoleTemplate template)
        => new(
            template.TemplateRoleId,
            template.ProductId,
            template.Name,
            [.. view.GetRoleTemplatePermissions(template.TemplateRoleId).OrderBy(key => key, StringComparer.Ordinal)]);
}
