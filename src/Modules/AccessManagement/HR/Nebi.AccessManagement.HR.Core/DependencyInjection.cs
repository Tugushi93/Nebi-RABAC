using Microsoft.Extensions.DependencyInjection;
using Nebi.AccessManagement.HR.Core.Application.Features.Assignments.CreateAssignment;
using Nebi.AccessManagement.HR.Core.Application.Features.Assignments.RemoveAssignment;
using Nebi.AccessManagement.HR.Core.Application.Features.Audit.GetAudit;
using Nebi.AccessManagement.HR.Core.Application.Features.GroupMembers.AddGroupMember;
using Nebi.AccessManagement.HR.Core.Application.Features.GroupMembers.GetGroupMembers;
using Nebi.AccessManagement.HR.Core.Application.Features.GroupMembers.RemoveGroupMember;
using Nebi.AccessManagement.HR.Core.Application.Features.Groups.CreateGroup;
using Nebi.AccessManagement.HR.Core.Application.Features.Groups.DeleteGroup;
using Nebi.AccessManagement.HR.Core.Application.Features.Groups.GetGroup;
using Nebi.AccessManagement.HR.Core.Application.Features.Groups.GetGroups;
using Nebi.AccessManagement.HR.Core.Application.Features.Groups.UpdateGroup;
using Nebi.AccessManagement.HR.Core.Application.Features.Permissions.AddRolePermission;
using Nebi.AccessManagement.HR.Core.Application.Features.Permissions.GetPermissions;
using Nebi.AccessManagement.HR.Core.Application.Features.Permissions.RemoveRolePermission;
using Nebi.AccessManagement.HR.Core.Application.Features.Roles.CreateRole;
using Nebi.AccessManagement.HR.Core.Application.Features.Roles.DeleteRole;
using Nebi.AccessManagement.HR.Core.Application.Features.Roles.GetRole;
using Nebi.AccessManagement.HR.Core.Application.Features.Roles.GetRoles;
using Nebi.AccessManagement.HR.Core.Application.Features.Roles.UpdateRole;
using Nebi.AccessManagement.HR.Core.Application.Features.Scopes.ConfigureAssignmentScope;
using Nebi.AccessManagement.HR.Core.Application.Features.Scopes.GetAssignmentScope;
using Nebi.AccessManagement.HR.Core.Application.Features.Scopes.RemoveAssignmentScope;
using Nebi.AccessManagement.HR.Core.Application.Features.Users.GetUserAccess;
using Nebi.AccessManagement.HR.Core.Application.Features.Users.GetUsers;

namespace Nebi.AccessManagement.HR.Core;

/// <summary>
/// Registers the HR use cases.
/// </summary>
/// <remarks>
/// Application only. The ports this assembly declares are implemented and registered by
/// HR.Infrastructure; the controller by HR.Presentation. One registration per use case:
/// there is no assembly scan, so what HR can do is visible here rather than discovered at run
/// time. A handler is scoped because it reads a configuration view that must not be shared across
/// requests.
/// </remarks>
public static class DependencyInjection
{
    public static IServiceCollection AddHRCore(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Administrative authorization, checked by every HR use case on every operation.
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

        // Scopes
        services.AddScoped<ConfigureAssignmentScopeHandler>();
        services.AddScoped<GetAssignmentScopeHandler>();
        services.AddScoped<RemoveAssignmentScopeHandler>();

        return services;
    }
}
