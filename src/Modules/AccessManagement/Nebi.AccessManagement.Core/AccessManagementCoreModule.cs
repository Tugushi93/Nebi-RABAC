using Microsoft.Extensions.DependencyInjection;
using Nebi.AccessManagement.Core.Application;
using Nebi.AccessManagement.Core.Application.Features.Assignments.CreateAssignment;
using Nebi.AccessManagement.Core.Application.Features.Assignments.RemoveAssignment;
using Nebi.AccessManagement.Core.Application.Features.Audit.GetAuditHistory;
using Nebi.AccessManagement.Core.Application.Features.Groups.CreateGroup;
using Nebi.AccessManagement.Core.Application.Features.Groups.DeleteGroup;
using Nebi.AccessManagement.Core.Application.Features.Groups.GetGroup;
using Nebi.AccessManagement.Core.Application.Features.Groups.GetGroupMembers;
using Nebi.AccessManagement.Core.Application.Features.Groups.ListGroups;
using Nebi.AccessManagement.Core.Application.Features.Groups.UpdateGroup;
using Nebi.AccessManagement.Core.Application.Features.Organizations.ListOrganizations;
using Nebi.AccessManagement.Core.Application.Features.Permissions.AttachPermissionToRole;
using Nebi.AccessManagement.Core.Application.Features.Permissions.ListProductPermissions;
using Nebi.AccessManagement.Core.Application.Features.Permissions.RemovePermissionFromRole;
using Nebi.AccessManagement.Core.Application.Features.Products.GetProductConfiguration;
using Nebi.AccessManagement.Core.Application.Features.Products.ListProducts;
using Nebi.AccessManagement.Core.Application.Features.Roles.CreateRole;
using Nebi.AccessManagement.Core.Application.Features.Roles.DeleteRole;
using Nebi.AccessManagement.Core.Application.Features.Roles.GetRole;
using Nebi.AccessManagement.Core.Application.Features.Roles.ListRoles;
using Nebi.AccessManagement.Core.Application.Features.Roles.UpdateRole;
using Nebi.AccessManagement.Core.Application.Features.Scopes.ConfigureAssignmentScope;
using Nebi.AccessManagement.Core.Application.Features.Scopes.GetAssignmentScope;
using Nebi.AccessManagement.Core.Application.Features.Scopes.RemoveAssignmentScope;
using Nebi.AccessManagement.Core.Application.Features.Groups.AddGroupMember;
using Nebi.AccessManagement.Core.Application.Features.Users.GetUserAccess;
using Nebi.AccessManagement.Core.Application.Features.Users.ListProductUsers;
using Nebi.AccessManagement.Core.Application.Features.Groups.RemoveGroupMember;
using Nebi.AccessManagement.Core.Application.ProductIntegrations;
using Nebi.AccessManagement.Core.Application.ProductIntegrations.Hr;

namespace Nebi.AccessManagement.Core;

/// <summary>
/// Registration entry point for the AccessManagement module's Core layer.
/// </summary>
/// <remarks>
/// The handlers are internal, so the composition root cannot register them itself. It wires
/// modules; a module wires its own insides. Each use case is registered explicitly: there is no
/// assembly scan, so what exists is visible here rather than discovered at runtime.
/// </remarks>
public static class AccessManagementCoreModule
{
    public static IServiceCollection AddAccessManagementCore(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<AccessContextGuard>();
        services.AddScoped<Application.Features.Platform.PlatformGuard>();

        services.AddSingleton<IProductScopeIntegration, HrScopeIntegration>();
        services.AddSingleton<ProductIntegrationRegistry>();

        services.AddScoped<Application.Features.Context.GetAccessManagementContext.GetAccessManagementContextHandler>();

        services.AddScoped<CreateGroupHandler>();
        services.AddScoped<UpdateGroupHandler>();
        services.AddScoped<DeleteGroupHandler>();
        services.AddScoped<GetGroupHandler>();
        services.AddScoped<ListGroupsHandler>();
        services.AddScoped<GetGroupMembersHandler>();
        services.AddScoped<AddGroupMemberHandler>();
        services.AddScoped<RemoveGroupMemberHandler>();

        services.AddScoped<CreateRoleHandler>();
        services.AddScoped<UpdateRoleHandler>();
        services.AddScoped<DeleteRoleHandler>();
        services.AddScoped<GetRoleHandler>();
        services.AddScoped<ListRolesHandler>();

        services.AddScoped<ListProductPermissionsHandler>();
        services.AddScoped<AttachPermissionToRoleHandler>();
        services.AddScoped<RemovePermissionFromRoleHandler>();

        services.AddScoped<CreateAssignmentHandler>();
        services.AddScoped<RemoveAssignmentHandler>();

        services.AddScoped<ListProductUsersHandler>();
        services.AddScoped<GetUserAccessHandler>();

        services.AddScoped<ConfigureAssignmentScopeHandler>();
        services.AddScoped<GetAssignmentScopeHandler>();
        services.AddScoped<RemoveAssignmentScopeHandler>();

        services.AddScoped<ListProductsHandler>();
        services.AddScoped<GetProductConfigurationHandler>();
        services.AddScoped<ListOrganizationsHandler>();
        services.AddScoped<GetAuditHistoryHandler>();

        // The platform tier: the one authority above the organization.
        services.AddScoped<Application.Features.Platform.OrganizationAdministrationHandler>();
        services.AddScoped<Application.Features.Platform.OrganizationProductHandler>();
        services.AddScoped<Application.Features.Platform.OrganizationAdministratorHandler>();
        services.AddScoped<Application.Features.Platform.RoleTemplateHandler>();
        services.AddScoped<Application.Features.Platform.PlatformAuditHandler>();

        return services;
    }
}
