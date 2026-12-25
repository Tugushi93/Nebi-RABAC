using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;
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
