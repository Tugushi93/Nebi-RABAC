using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.CRM.Infrastructure.Seed;
using Nebi.AccessManagement.Platform.Core.Application.Integrations;
using Nebi.AccessManagement.Platform.Infrastructure.Persistence;

namespace Nebi.AccessManagement.CRM.UnitTests.Fixtures;

/// <summary>
/// The configuration these tests start from: the platform's rows, CRM's own seed rows, and
/// the minimum of other products needed to prove CRM stays out of them.
/// </summary>
internal static class TestSeed
{
    public static AccessConfigurationTables Default()
        => AccessConfigurationSeed.Compose(
        [
            new Contribution(CrmSeedData.Tables),
            new Contribution(ForeignProducts.Tables)
        ]);

    /// <summary>The default seed with one table replaced.</summary>
    public static AccessConfigurationTables With(Func<AccessConfigurationTables, AccessConfigurationTables> change)
        => change(Default());

    /// <summary>The default seed with the CRM product disabled platform-wide.</summary>
    public static AccessConfigurationTables WithCrmDisabledGlobally()
        => With(tables => tables with
        {
            Products =
            [
                .. tables.Products.Select(product => product.ProductId == "crm"
                    ? product with { Status = EntityStatus.Disabled }
                    : product)
            ]
        });

    /// <summary>The default seed with one CRM permission retired from the catalogue.</summary>
    public static AccessConfigurationTables WithPermissionRetired(string permissionKey)
        => With(tables => tables with
        {
            Permissions =
            [
                .. tables.Permissions.Select(permission => permission.PermissionKey == permissionKey
                    ? permission with { Status = EntityStatus.Disabled }
                    : permission)
            ]
        });

    /// <summary>The default seed with CRM not enabled for one organization.</summary>
    public static AccessConfigurationTables WithoutProductIn(string organizationId)
        => With(tables => tables with
        {
            OrganizationProducts =
            [
                .. tables.OrganizationProducts.Where(row =>
                    !(row.ProductId == "crm" && row.OrganizationId == organizationId))
            ]
        });

    private sealed class Contribution(AccessConfigurationTables tables) : IAccessConfigurationSeedContribution
    {
        public AccessConfigurationTables Tables { get; } = tables;
    }
}

/// <summary>
/// Just enough of the other products for the isolation tests, owned by this test project.
/// </summary>
/// <remarks>
/// These are not the other products' real seeds and do not need to be. What a CRM isolation
/// test proves is that CRM cannot see or touch a row of another product; which rows those are
/// is immaterial, so they are declared here rather than by referencing another product's source.
/// The identifiers mirror the real seed so the expectations read the same as the HTTP scenarios.
/// </remarks>
internal static class ForeignProducts
{
    public static AccessConfigurationTables Tables => new()
    {
        Products =
        [
            new Product("chat", "Nebi Chat", AuthorizationMode.StandardRbac, EntityStatus.Active),
            new Product("hr", "Nebi HR", AuthorizationMode.ScopedRbac, EntityStatus.Active),
        ],
        Permissions =
        [
            new Permission("chat.message.read", "chat", ScopeDimension.None, EntityStatus.Active),
            new Permission("hr.employee.list", "hr", ScopeDimension.Person, EntityStatus.Active),
            new Permission("hr.employee.read", "hr", ScopeDimension.Person, EntityStatus.Active),
        ],
        OrganizationProducts =
        [
            new OrganizationProduct("org-a", "chat", EntityStatus.Active),
            new OrganizationProduct("org-a", "hr", EntityStatus.Active),
            new OrganizationProduct("org-b", "hr", EntityStatus.Active),
        ],
        Roles =
        [
            new Role("role-a-chat-participant", "Chat Participant", "chat", "org-a", RoleType.Custom),
            new Role("role-a-hr-manager", "HR Manager", "hr", "org-a", RoleType.Custom),
        ],
        RolePermissions =
        [
            new RolePermission("role-a-chat-participant", "chat.message.read"),
            new RolePermission("role-a-hr-manager", "hr.employee.list"),
            new RolePermission("role-a-hr-manager", "hr.employee.read"),
        ],
        Groups =
        [
            new Group("grp-a-chat-users", "Chat Users (A)", "chat", "org-a"),
            new Group("grp-a-hr-managers", "HR Managers (A)", "hr", "org-a"),
        ],
        GroupMemberships =
        [
            new GroupMembership("mem-levan-a", "grp-a-chat-users"),
            new GroupMembership("mem-giorgi-a", "grp-a-hr-managers"),
        ],
        Assignments =
        [
            new Assignment("assignment-a-chat", "org-a", "grp-a-chat-users", "role-a-chat-participant"),
            new Assignment("assignment-a-hr-manager", "org-a", "grp-a-hr-managers", "role-a-hr-manager"),
        ]
    };
}
