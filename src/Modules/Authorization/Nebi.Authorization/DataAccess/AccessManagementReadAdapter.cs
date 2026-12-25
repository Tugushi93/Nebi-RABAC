using Microsoft.Extensions.DependencyInjection;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.Authorization.Features.Decide;
using AmEntities = Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.Authorization.DataAccess;

/// <summary>
/// Registration entry point for the Authorization module's Infrastructure layer.
/// </summary>
public static class AuthorizationInfrastructureModule
{
    public static IServiceCollection AddAuthorizationInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<IAccessConfigurationReadPort, AccessManagementReadAdapter>();

        return services;
    }
}

/// <summary>
/// Reads access configuration from the AccessManagement module and presents it in the shape the
/// Authorization module defined for itself.
/// </summary>
/// <remarks>
/// <para>
/// This is the only place in the Authorization module that knows AccessManagement exists. The
/// engine depends on its own port and its own read model; the dependency on the owning module
/// lives here, in one adapter, in the Infrastructure layer. Moving Authorization to its own
/// service means replacing this class with an HTTP client and changing nothing else.
/// </para>
/// <para>
/// The call is in process. There is no network hop between two modules in the same host, and no
/// second copy of the configuration to keep in step: this reads the one authoritative store.
/// </para>
/// </remarks>
internal sealed class AccessManagementReadAdapter : IAccessConfigurationReadPort
{
    private readonly IAccessConfigurationReader _reader;

    public AccessManagementReadAdapter(IAccessConfigurationReader reader)
    {
        _reader = reader;
    }

    public IAccessConfigurationSnapshot GetSnapshot() => new Snapshot(_reader.GetCurrent());

    /// <summary>
    /// One published configuration, mapped on demand.
    /// </summary>
    /// <remarks>
    /// The view behind this never changes, so a decision that takes one snapshot and asks it ten
    /// questions gets ten answers from the same configuration. Mapping per call rather than up
    /// front avoids translating the whole configuration to answer one question.
    /// </remarks>
    private sealed class Snapshot : IAccessConfigurationSnapshot
    {
        private readonly AccessConfigurationView _view;

        public Snapshot(AccessConfigurationView view) => _view = view;

        public AuthorizationUser? FindUser(string userId)
            => _view.FindUser(userId) is { } user
                ? new AuthorizationUser(user.UserId, MapStatus(user.Status))
                : null;

        public AuthorizationOrganization? FindOrganization(string organizationId)
            => _view.FindOrganization(organizationId) is { } organization
                ? new AuthorizationOrganization(organization.OrganizationId, MapStatus(organization.Status))
                : null;

        public bool IsActiveMember(string userId, string organizationId)
            => _view.IsActiveMember(userId, organizationId);

        public AuthorizationMembership? FindMembership(string userId, string organizationId)
            => _view.FindMembership(userId, organizationId) is { } membership
                ? new AuthorizationMembership(membership.MembershipId, MapStatus(membership.Status))
                : null;

        public AuthorizationProduct? FindProduct(string productId)
            => _view.FindProduct(productId) is { } product
                ? new AuthorizationProduct(product.ProductId, MapStatus(product.Status))
                : null;

        public AuthorizationPermission? FindPermission(string permissionKey)
            => _view.FindPermission(permissionKey) is { } permission
                ? new AuthorizationPermission(
                    permission.PermissionKey,
                    permission.ProductId,
                    MapDimension(permission.TargetDimension),
                    MapStatus(permission.Status))
                : null;

        public IReadOnlyList<AuthorizationAssignment> GetAssignments(string userId, string organizationId, string productId)
            => [.. _view.GetAssignments(userId, organizationId, productId).Select(MapAssignment)];

        public AuthorizationEmployee? FindEmployee(string employeeId)
            => Map(_view.FindEmployee(employeeId));

        public bool IsDirectoryGroupMember(string directoryGroupId, string employeeId)
            => _view.IsDirectoryGroupMember(directoryGroupId, employeeId);

        public bool IsProductEnabledForOrganization(string organizationId, string productId)
            => _view.IsProductEnabledForOrganization(organizationId, productId);

        public bool IsProductSubscribed(string organizationId, string productId)
            => _view.FindOrganizationProduct(organizationId, productId) is
                { Status: AmEntities.EntityStatus.Active };

        public AuthorizationDirectoryGroup? FindDirectoryGroup(string directoryGroupId)
            => _view.FindDirectoryGroup(directoryGroupId) is { } group
                ? new AuthorizationDirectoryGroup(group.DirectoryGroupId, group.OrganizationId)
                : null;

        private static AuthorizationEmployee? Map(AmEntities.Employee? employee)
            => employee is null
                ? null
                : new AuthorizationEmployee(employee.EmployeeId, employee.OrganizationId, employee.UserId);

        public AuthorizationBrand? FindBrand(string brandId)
            => _view.FindBrand(brandId) is { } brand
                ? new AuthorizationBrand(brand.BrandId, brand.OrganizationId)
                : null;

        public bool IsBrandAvailable(string organizationId, string productId, string brandId)
            => _view.IsBrandAvailable(organizationId, productId, brandId);

        public IReadOnlyList<string> GetAvailableBrandIds(string organizationId, string productId)
            => [.. _view.GetBrands(organizationId)
                .Where(brand => _view.IsBrandAvailable(organizationId, productId, brand.BrandId))
                .Select(brand => brand.BrandId)
                .OrderBy(brandId => brandId, StringComparer.Ordinal)];

        public IReadOnlyList<AuthorizationEmployee> FindEmployeesOfUser(string userId, string organizationId)
            => [.. _view.Employees
                .Where(employee =>
                    employee.UserId is not null &&
                    string.Equals(employee.UserId, userId, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(employee.OrganizationId, organizationId, StringComparison.OrdinalIgnoreCase))
                .Select(employee => new AuthorizationEmployee(employee.EmployeeId, employee.OrganizationId, employee.UserId))
                .OrderBy(employee => employee.EmployeeId, StringComparer.Ordinal)];

        private static AuthorizationAssignment MapAssignment(AssignmentView assignment) => new(
            assignment.AssignmentId,
            assignment.GroupId,
            assignment.GroupName,
            assignment.RoleId,
            assignment.RoleName,
            assignment.OrganizationId,
            assignment.ProductId,
            assignment.PermissionKeys,
            [.. assignment.Scopes.Select(MapScope)]);

        private static AuthorizationScopeRow MapScope(AmEntities.AssignmentScope scope)
            => new(scope.AssignmentScopeId, MapKind(scope.Kind), scope.Value);

        private static EntityStatus MapStatus(AmEntities.EntityStatus status) => status switch
        {
            AmEntities.EntityStatus.Active => EntityStatus.Active,
            AmEntities.EntityStatus.Disabled => EntityStatus.Disabled,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unmapped entity status.")
        };

        private static ScopeDimension MapDimension(AmEntities.ScopeDimension dimension) => dimension switch
        {
            AmEntities.ScopeDimension.None => ScopeDimension.None,
            AmEntities.ScopeDimension.Person => ScopeDimension.Person,
            AmEntities.ScopeDimension.Brand => ScopeDimension.Brand,
            _ => throw new ArgumentOutOfRangeException(nameof(dimension), dimension, "Unmapped scope dimension.")
        };

        // Mapped case by case rather than by casting the numeric value. The two enums happen to
        // agree today; a cast would turn a future divergence into a silently wrong scope rule
        // instead of a compile error.
        private static ScopeKind MapKind(AmEntities.ScopeKind kind) => kind switch
        {
            AmEntities.ScopeKind.Person => ScopeKind.Person,
            AmEntities.ScopeKind.DirectoryGroup => ScopeKind.DirectoryGroup,
            AmEntities.ScopeKind.EveryoneInOrganization => ScopeKind.EveryoneInOrganization,
            AmEntities.ScopeKind.Self => ScopeKind.Self,
            AmEntities.ScopeKind.Brand => ScopeKind.Brand,
            AmEntities.ScopeKind.AllBrandsOfOrganization => ScopeKind.AllBrandsOfOrganization,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unmapped scope kind.")
        };
    }
}
