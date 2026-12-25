using Microsoft.Extensions.DependencyInjection;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Assignments.CreateAssignment;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Assignments.RemoveAssignment;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Audit.GetAudit;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Brands.GetAvailableBrands;
using Nebi.AccessManagement.Tikito.Core.Application.Features.GroupMembers.AddGroupMember;
using Nebi.AccessManagement.Tikito.Core.Application.Features.GroupMembers.GetGroupMembers;
using Nebi.AccessManagement.Tikito.Core.Application.Features.GroupMembers.RemoveGroupMember;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Groups.CreateGroup;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Groups.DeleteGroup;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Groups.GetGroup;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Groups.GetGroups;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Groups.UpdateGroup;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Permissions.AddRolePermission;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Permissions.GetPermissions;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Permissions.RemoveRolePermission;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Roles.CreateRole;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Roles.DeleteRole;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Roles.GetRole;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Roles.GetRoles;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Roles.UpdateRole;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Scopes.ConfigureAssignmentScope;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Scopes.GetAssignmentScope;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Scopes.RemoveAssignmentScope;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Users.GetUserAccess;
using Nebi.AccessManagement.Tikito.Core.Application.Features.Users.GetUsers;

namespace Nebi.AccessManagement.Tikito.Core;

/// <summary>
/// Registers Tikito's use cases. One registration per slice; nothing here knows a transport.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddTikitoCore(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Administrative authorization, checked by every Tikito use case on every operation.
        services.AddScoped<Application.AccessContextGuard>();

        // Groups
        services.AddScoped<GetGroupsHandler>();
        services.AddScoped<GetGroupHandler>();
        services.AddScoped<CreateGroupHandler>();
        services.AddScoped<UpdateGroupHandler>();
        services.AddScoped<DeleteGroupHandler>();

        // GroupMembers
        services.AddScoped<GetGroupMembersHandler>();
        services.AddScoped<AddGroupMemberHandler>();
        services.AddScoped<RemoveGroupMemberHandler>();

        // Roles
        services.AddScoped<GetRolesHandler>();
        services.AddScoped<GetRoleHandler>();
        services.AddScoped<CreateRoleHandler>();
        services.AddScoped<UpdateRoleHandler>();
        services.AddScoped<DeleteRoleHandler>();

        // Permissions
        services.AddScoped<GetPermissionsHandler>();
        services.AddScoped<AddRolePermissionHandler>();
        services.AddScoped<RemoveRolePermissionHandler>();

        // Assignments
        services.AddScoped<CreateAssignmentHandler>();
        services.AddScoped<RemoveAssignmentHandler>();

        // Users
        services.AddScoped<GetUsersHandler>();
        services.AddScoped<GetUserAccessHandler>();

        // Audit
        services.AddScoped<GetAuditHandler>();

        // Scopes: which brands an assignment reaches.
        services.AddScoped<ConfigureAssignmentScopeHandler>();
        services.AddScoped<GetAssignmentScopeHandler>();
        services.AddScoped<RemoveAssignmentScopeHandler>();

        // Brands: the platform's brands, as Tikito may reach them here.
        services.AddScoped<GetAvailableBrandsHandler>();

        return services;
    }
}
