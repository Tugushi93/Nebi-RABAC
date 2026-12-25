using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.HR.Infrastructure.Seed;
using Nebi.AccessManagement.Platform.Core.Application.Integrations;
using Nebi.AccessManagement.Platform.Infrastructure.Persistence;

namespace Nebi.AccessManagement.HR.UnitTests.Fixtures;

/// <summary>
/// The configuration these tests start from: the platform's rows, HR's own seed rows, and
/// the minimum of other products needed to prove HR stays out of them.
/// </summary>
internal static class TestSeed
{
    public static AccessConfigurationTables Default()
        => AccessConfigurationSeed.Compose(
        [
            new Contribution(HrSeedData.Tables),
            new Contribution(ForeignProducts.Tables)
        ]);

    /// <summary>The default seed with one table replaced.</summary>
    public static AccessConfigurationTables With(Func<AccessConfigurationTables, AccessConfigurationTables> change)
        => change(Default());

    /// <summary>The default seed with the HR product disabled platform-wide.</summary>
    public static AccessConfigurationTables WithHrDisabledGlobally()
        => With(tables => tables with
        {
            Products =
            [
                .. tables.Products.Select(product => product.ProductId == "hr"
                    ? product with { Status = EntityStatus.Disabled }
                    : product)
            ]
        });

    /// <summary>The default seed with one HR permission retired from the catalogue.</summary>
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

    /// <summary>The default seed with HR not enabled for one organization.</summary>
    public static AccessConfigurationTables WithoutProductIn(string organizationId)
        => With(tables => tables with
        {
            OrganizationProducts =
            [
                .. tables.OrganizationProducts.Where(row =>
                    !(row.ProductId == "hr" && row.OrganizationId == organizationId))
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
/// These are not the other products' real seeds and do not need to be. What a HR isolation
/// test proves is that HR cannot see or touch a row of another product; which rows those are
/// is immaterial, so they are declared here rather than by referencing another product's source.
/// The identifiers mirror the real seed so the expectations read the same as the HTTP scenarios.
/// </remarks>
internal static class ForeignProducts
{
    public static AccessConfigurationTables Tables => new()
    {
        Products =
        [
            new Product("crm", "Nebi CRM", AuthorizationMode.StandardRbac, EntityStatus.Active),
            new Product("chat", "Nebi Chat", AuthorizationMode.StandardRbac, EntityStatus.Active),
        ],
        Permissions =
        [
            new Permission("crm.customer.list", "crm", ScopeDimension.None, EntityStatus.Active),
            new Permission("crm.customer.read", "crm", ScopeDimension.None, EntityStatus.Active),
            new Permission("chat.message.read", "chat", ScopeDimension.None, EntityStatus.Active),
        ],
        OrganizationProducts =
        [
            new OrganizationProduct("org-a", "crm", EntityStatus.Active),
            new OrganizationProduct("org-b", "crm", EntityStatus.Active),
            new OrganizationProduct("org-a", "chat", EntityStatus.Active),
        ],
        Roles =
        [
            new Role("role-a-crm-operator", "CRM Operator", "crm", "org-a", RoleType.Custom),
            new Role("role-a-chat-participant", "Chat Participant", "chat", "org-a", RoleType.Custom),
        ],
        RolePermissions =
        [
            new RolePermission("role-a-crm-operator", "crm.customer.list"),
            new RolePermission("role-a-crm-operator", "crm.customer.read"),
            new RolePermission("role-a-chat-participant", "chat.message.read"),
        ],
        Groups =
        [
            new Group("grp-a-crm-operators", "CRM Operators (A)", "crm", "org-a"),
            new Group("grp-a-chat-users", "Chat Users (A)", "chat", "org-a"),
        ],
        GroupMemberships =
        [
            new GroupMembership("mem-dato-a", "grp-a-crm-operators"),
            new GroupMembership("mem-levan-a", "grp-a-chat-users"),
        ],
        Assignments =
        [
            new Assignment("assignment-a-crm-operator", "org-a", "grp-a-crm-operators", "role-a-crm-operator"),
            new Assignment("assignment-a-chat", "org-a", "grp-a-chat-users", "role-a-chat-participant"),
        ]
    };
}
