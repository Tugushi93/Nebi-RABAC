using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nebi.AccessManagement.MockData.Development;
using Nebi.AccessManagement.MockData.Domain;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.Authorization;
using AmScopeKind = Nebi.AccessManagement.MockData.Domain.Entities.ScopeKind;
using AmEntityStatus = Nebi.AccessManagement.MockData.Domain.Entities.EntityStatus;
using Nebi.AccessManagement.MockData.Domain.Services;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core;
using Nebi.AccessManagement.Platform.Core.Application.Integrations;
using Nebi.AccessManagement.Platform.Infrastructure;
using Nebi.AccessManagement.Platform.Infrastructure.Persistence;
using Nebi.Api.Composition;
using Nebi.Authorization.Common.Errors;
using Nebi.Authorization.DataAccess;
using Nebi.Authorization.Features.Decide;
using static Nebi.AccessManagement.MockData.Development.ExtendedDirectory;

namespace Nebi.Api.IntegrationTests.Seed;

/// <summary>
/// The Extended development dataset is validated like production configuration: every store
/// invariant, the functional size targets, determinism, and the authorization decisions of every
/// representative user and manual-testing scenario.
/// </summary>
public class ExtendedSeedTests
{
    // ---- composition ----------------------------------------------------------------------------

    private static IReadOnlyList<IAccessConfigurationSeedContribution> Contributions(SeedProfile profile)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>("Seed:Profile", profile.ToString())])
            .Build();
        var services = new ServiceCollection();
        services.AddProductIntegrations(configuration);
        using var provider = services.BuildServiceProvider();
        return [.. provider.GetServices<IAccessConfigurationSeedContribution>()];
    }

    public static AccessConfigurationTables Extended() => AccessConfigurationSeed.Compose(Contributions(SeedProfile.Extended), SeedProfile.Extended);

    public static AccessConfigurationTables Minimal() => AccessConfigurationSeed.Compose(Contributions(SeedProfile.Minimal), SeedProfile.Minimal);

    private static ServiceProvider Engine(AccessConfigurationTables tables)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddPlatformCore();
        services.AddPlatformInfrastructure(new ConfigurationBuilder().Build(), tables);
        services.AddNebiAuthorizationCore();
        services.AddAuthorizationInfrastructure();
        return services.BuildServiceProvider();
    }

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    // ---- invariants -----------------------------------------------------------------------------

    [Fact]
    public void The_extended_seed_passes_every_store_invariant()
    {
        var errors = AccessConfigurationValidator.Validate(new AccessConfigurationDraft(Extended()));

        Assert.True(errors.Count == 0, "Extended seed is not valid:\n" + string.Join("\n", errors));
    }

    [Fact]
    public void The_minimal_seed_is_contained_unchanged_in_the_extended_seed()
    {
        var minimal = Minimal();
        var extended = Extended();

        void Contains<T>(IReadOnlyList<T> small, IReadOnlyList<T> large, string table)
        {
            var set = large.ToHashSet();
            var missing = small.Where(row => !set.Contains(row)).ToArray();
            Assert.True(missing.Length == 0, $"{table}: {missing.Length} Minimal row(s) missing or changed in Extended, e.g. {missing.FirstOrDefault()}");
        }

        Contains(minimal.Organizations, extended.Organizations, nameof(minimal.Organizations));
        Contains(minimal.Users, extended.Users, nameof(minimal.Users));
        Contains(minimal.OrganizationMemberships, extended.OrganizationMemberships, nameof(minimal.OrganizationMemberships));
        Contains(minimal.Products, extended.Products, nameof(minimal.Products));
        Contains(minimal.Permissions, extended.Permissions, nameof(minimal.Permissions));
        Contains(minimal.RoleTemplates, extended.RoleTemplates, nameof(minimal.RoleTemplates));
        Contains(minimal.OrganizationProducts, extended.OrganizationProducts, nameof(minimal.OrganizationProducts));
        Contains(minimal.Roles, extended.Roles, nameof(minimal.Roles));
        Contains(minimal.RolePermissions, extended.RolePermissions, nameof(minimal.RolePermissions));
        Contains(minimal.Groups, extended.Groups, nameof(minimal.Groups));
        Contains(minimal.GroupMemberships, extended.GroupMemberships, nameof(minimal.GroupMemberships));
        Contains(minimal.Assignments, extended.Assignments, nameof(minimal.Assignments));
        Contains(minimal.AssignmentScopes, extended.AssignmentScopes, nameof(minimal.AssignmentScopes));
        Contains(minimal.Departments, extended.Departments, nameof(minimal.Departments));
        Contains(minimal.Employees, extended.Employees, nameof(minimal.Employees));
        Contains(minimal.DirectoryGroups, extended.DirectoryGroups, nameof(minimal.DirectoryGroups));
        Contains(minimal.DirectoryGroupMembers, extended.DirectoryGroupMembers, nameof(minimal.DirectoryGroupMembers));
        Contains(minimal.Brands, extended.Brands, nameof(minimal.Brands));
        Contains(minimal.OrganizationProductBrands, extended.OrganizationProductBrands, nameof(minimal.OrganizationProductBrands));
    }

    [Fact]
    public void Identifiers_the_validator_does_not_check_are_unique_too()
    {
        var tables = Extended();

        Assert.Equal(tables.Employees.Count, tables.Employees.Select(e => e.EmployeeId).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(tables.Departments.Count, tables.Departments.Select(d => d.DepartmentId).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(tables.OrganizationProducts.Count, tables.OrganizationProducts.Select(p => p.OrganizationId + "/" + p.ProductId).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(tables.RolePermissions.Count, tables.RolePermissions.Select(p => p.RoleId + "/" + p.PermissionKey).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(tables.Users.Count, tables.Users.Select(u => u.DisplayName).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Every_employee_link_points_at_an_active_or_disabled_member_of_the_same_organization()
    {
        var tables = Extended();
        var memberships = tables.OrganizationMemberships.ToLookup(m => m.UserId, StringComparer.OrdinalIgnoreCase);

        foreach (var employee in tables.Employees.Where(e => e.UserId is not null))
        {
            Assert.True(memberships[employee.UserId!].Any(m => m.OrganizationId == employee.OrganizationId),
                $"{employee.EmployeeId} is linked to {employee.UserId}, who has no membership of {employee.OrganizationId}.");
        }

        // One user has at most one employee record per organization: the authoritative link is unambiguous.
        var duplicates = tables.Employees.Where(e => e.UserId is not null).GroupBy(e => e.UserId + "/" + e.OrganizationId).Where(g => g.Count() > 1).Select(g => g.Key).ToArray();
        Assert.True(duplicates.Length == 0, "Users with two employee records in one organization: " + string.Join(", ", duplicates));
    }

    [Fact]
    public void Every_group_member_holds_a_membership_of_the_groups_organization_and_every_group_holds_somebody_or_is_deliberately_empty()
    {
        var tables = Extended();
        var memberships = tables.OrganizationMemberships.ToDictionary(m => m.MembershipId, StringComparer.OrdinalIgnoreCase);
        var groups = tables.Groups.ToDictionary(g => g.GroupId, StringComparer.OrdinalIgnoreCase);

        foreach (var link in tables.GroupMemberships)
        {
            Assert.Equal(groups[link.GroupId].OrganizationId, memberships[link.OrganizationMembershipId].OrganizationId);
        }

        var membersPerGroup = tables.GroupMemberships.ToLookup(l => l.GroupId, StringComparer.OrdinalIgnoreCase);
        var empty = tables.Groups.Where(g => !membersPerGroup[g.GroupId].Any()).Select(g => g.GroupId).ToArray();
        Assert.True(empty.Length == 0, "Groups without members: " + string.Join(", ", empty));

        var assignmentsPerGroup = tables.Assignments.ToLookup(a => a.GroupId, StringComparer.OrdinalIgnoreCase);
        var idle = tables.Groups.Where(g => !assignmentsPerGroup[g.GroupId].Any()).Select(g => g.GroupId).ToArray();
        Assert.True(idle.Length == 0, "Groups without an assignment: " + string.Join(", ", idle));
    }

    [Fact]
    public void Scope_rows_match_the_dimension_the_product_evaluates()
    {
        var tables = Extended();
        var assignments = tables.Assignments.ToDictionary(a => a.AssignmentId, StringComparer.OrdinalIgnoreCase);
        var groups = tables.Groups.ToDictionary(g => g.GroupId, StringComparer.OrdinalIgnoreCase);

        foreach (var row in tables.AssignmentScopes)
        {
            var product = groups[assignments[row.AssignmentId].GroupId].ProductId;
            var personKind = row.Kind is AmScopeKind.Person or AmScopeKind.DirectoryGroup or AmScopeKind.Self or AmScopeKind.EveryoneInOrganization;
            Assert.True(product is "hr" || (product is "tikito" && !personKind), $"{row.AssignmentScopeId}: kind {row.Kind} is not evaluated by {product}.");
        }
    }

    [Fact]
    public void Default_roles_are_provisioned_at_most_once_per_template_and_organization_and_only_where_the_product_is_subscribed()
    {
        var tables = Extended();
        var subscribed = tables.OrganizationProducts.Select(p => p.OrganizationId + "/" + p.ProductId).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var duplicates = tables.Roles.Where(r => r.RoleType == RoleType.Default).GroupBy(r => r.OrganizationId + "/" + r.TemplateRoleId).Where(g => g.Count() > 1).Select(g => g.Key).ToArray();
        Assert.True(duplicates.Length == 0, "Duplicate provisioning: " + string.Join(", ", duplicates));

        var unsubscribed = tables.Roles.Where(r => !subscribed.Contains(r.OrganizationId + "/" + r.ProductId)).Select(r => r.RoleId).ToArray();
        Assert.True(unsubscribed.Length == 0, "Roles of a product the organization never subscribed to: " + string.Join(", ", unsubscribed));
    }

    // ---- size and determinism -------------------------------------------------------------------

    public static readonly (string Entity, Func<AccessConfigurationTables, int> Count, int Target)[] Targets =
    [
        ("Organizations", t => t.Organizations.Count, 6),
        ("Users", t => t.Users.Count, 200),
        ("Employees", t => t.Employees.Count, 250),
        ("Organizational units", t => t.Departments.Count, 40),
        ("Directory groups", t => t.DirectoryGroups.Count, 60),
        ("Brands", t => t.Brands.Count, 30),
        ("Custom roles", t => t.Roles.Count(r => r.RoleType == RoleType.Custom), 40),
        ("Groups", t => t.Groups.Count, 80),
        ("Assignments", t => t.Assignments.Count, 120),
        ("Assignment scope rows", t => t.AssignmentScopes.Count, 200)
    ];

    [Fact]
    public void The_extended_seed_meets_every_functional_size_target()
    {
        var tables = Extended();
        var short_ = Targets.Where(t => t.Count(tables) < t.Target).Select(t => $"{t.Entity}: {t.Count(tables)} < {t.Target}").ToArray();

        Assert.True(short_.Length == 0, string.Join("; ", short_));
    }

    [Fact]
    public void Composing_either_profile_twice_yields_identical_tables()
    {
        Assert.Equal(JsonSerializer.Serialize(Extended(), Json), JsonSerializer.Serialize(Extended(), Json));
        Assert.Equal(JsonSerializer.Serialize(Minimal(), Json), JsonSerializer.Serialize(Minimal(), Json));
    }

    [Fact]
    public void A_store_built_from_the_extended_seed_starts_at_revision_one_with_the_same_rows()
    {
        var tables = Extended();
        using var first = Engine(tables);
        using var second = Engine(tables);

        var a = first.GetRequiredService<IAccessConfigurationReader>().GetCurrent();
        var b = second.GetRequiredService<IAccessConfigurationReader>().GetCurrent();

        Assert.Equal(1, a.Revision);
        Assert.Equal(JsonSerializer.Serialize(a.Tables with { Revision = 0 }, Json), JsonSerializer.Serialize(b.Tables with { Revision = 0 }, Json));
        Assert.Equal(tables.Users.Count, a.Tables.Users.Count);
    }

    [Fact]
    public void The_profile_option_defaults_to_minimal_and_reads_extended_case_insensitively()
    {
        Assert.Equal(SeedProfile.Minimal, SeedProfileOptions.Parse(null));
        Assert.Equal(SeedProfile.Minimal, SeedProfileOptions.Parse("nonsense"));
        Assert.Equal(SeedProfile.Extended, SeedProfileOptions.Parse("extended"));
        Assert.True(Minimal().Users.Count < Extended().Users.Count);
        Assert.Equal(17, Minimal().Users.Count);
    }

    // ---- decisions ------------------------------------------------------------------------------

    public static TheoryData<string> ScenarioIds => new([.. ExtendedSeedScenarios.All.Select(s => s.Id)]);

    [Theory]
    [MemberData(nameof(ScenarioIds))]
    public void Every_manual_testing_scenario_is_decided_exactly_as_documented(string id)
    {
        var scenario = ExtendedSeedScenarios.All.Single(s => s.Id == id);
        using var provider = Engine(Extended());
        var engine = provider.GetRequiredService<IAuthorizationDecisionService>();

        var result = engine.Decide(new AuthorizationDecisionInput
        {
            UserId = scenario.UserId,
            OrganizationId = scenario.OrganizationId,
            ProductId = scenario.ProductId,
            PermissionKey = scenario.PermissionKey,
            TargetType = scenario.TargetType,
            TargetId = scenario.TargetId
        });

        Assert.True(scenario.ExpectedAllowed == result.Allowed, $"{id} {scenario.Title}: expected allowed={scenario.ExpectedAllowed}, got {result.Allowed} ({result.Reason}).");
        Assert.Equal(scenario.ExpectedReason, result.Reason);
        if (scenario.ExpectedVia.Length > 0)
        {
            Assert.Equal(scenario.ExpectedVia.OrderBy(v => v, StringComparer.Ordinal), result.Via.OrderBy(v => v, StringComparer.Ordinal));
        }
    }

    [Fact]
    public void Representative_users_hold_what_their_scenarios_say_across_products()
    {
        using var provider = Engine(Extended());
        var engine = provider.GetRequiredService<IAuthorizationDecisionService>();
        EffectivePermissionsResult Of(string user, string org, string product) => engine.GetEffectivePermissions(new EffectivePermissionsInput { UserId = user, OrganizationId = org, ProductId = product });
        ScopeResolutionResult Listing(string user, string org, string product, string key) => engine.ResolveScope(new ScopeResolutionInput { UserId = user, OrganizationId = org, ProductId = product, PermissionKey = key });

        // A: four products in org-a.
        Assert.Contains("hr.vacation.approve", Of(ScenarioA, OrgA, "hr").EffectivePermissions);
        Assert.Equal(["brand-a-1", "brand-a-2"], Listing(ScenarioA, OrgA, "tikito", "tikito.ticket.list").Scope!.BrandIds);
        Assert.Equal(["chat.message.send"], Of(ScenarioA, OrgA, "chat").EffectivePermissions);
        Assert.Equal(["crm.customer.list", "crm.customer.read"], Of(ScenarioA, OrgA, "crm").EffectivePermissions);

        // B: administrator in A, employee in B.
        Assert.True(Listing(ScenarioB, OrgA, "hr", "hr.employee.list").Scope!.EveryoneInOrganization);
        Assert.Equal(["emp-b-engineering-2"], Listing(ScenarioB, OrgB, "hr", "hr.employee.list").Scope!.PersonIds);

        // C: Tikito in A, CRM in B, nothing crosswise.
        Assert.Equal(["brand-a-1"], Listing(ScenarioC, OrgA, "tikito", "tikito.ticket.list").Scope!.BrandIds);
        Assert.Contains("crm.customer.update", Of(ScenarioC, OrgB, "crm").EffectivePermissions);
        Assert.Empty(Of(ScenarioC, OrgA, "crm").ConfiguredPermissions);
        Assert.Empty(Of(ScenarioC, OrgB, "tikito").ConfiguredPermissions);

        // D: read Finance / update Engineering; read brand-a-1 / close brand-a-2.
        Assert.Equal(["dg-a-finance-tree"], Listing(ScenarioD, OrgA, "hr", "hr.employee.read").Scope!.DirectoryGroupIds.Where(g => g == "dg-a-finance-tree"));
        Assert.Equal(["dg-a-engineering-tree"], Listing(ScenarioD, OrgA, "hr", "hr.employee.update").Scope!.DirectoryGroupIds);
        Assert.Equal(["brand-a-1"], Listing(ScenarioD, OrgA, "tikito", "tikito.ticket.read").Scope!.BrandIds);
        Assert.Equal(["brand-a-2"], Listing(ScenarioD, OrgA, "tikito", "tikito.ticket.close").Scope!.BrandIds);

        // E: nothing, anywhere.
        foreach (var product in new[] { "hr", "tikito", "chat", "crm" })
        {
            Assert.Empty(Of(ScenarioE, OrgA, product).ConfiguredPermissions);
        }

        // F: configured, not effective, user_disabled.
        var f = Of(ScenarioF, OrgA, "hr");
        Assert.NotEmpty(f.ConfiguredPermissions);
        Assert.Empty(f.EffectivePermissions);
        Assert.Equal(DecisionReasonCodes.UserDisabled, f.Reason);

        // G: active in A, disabled membership in B (configuration retained in B).
        Assert.NotEmpty(Of(ScenarioG, OrgA, "hr").EffectivePermissions);
        var g = Of(ScenarioG, OrgB, "hr");
        Assert.NotEmpty(g.ConfiguredPermissions);
        Assert.Empty(g.EffectivePermissions);
        Assert.Equal(DecisionReasonCodes.OrganizationNotAMember, g.Reason);

        // H: two independent assignments; losing one keeps access.
        var h = Of(ScenarioH, OrgA, "crm");
        Assert.Equal(2, h.Assignments.Count);
        var withoutOne = Extended();
        withoutOne = withoutOne with { Assignments = [.. withoutOne.Assignments.Where(a => a.AssignmentId != "assignment-a-customer-readers-second")] };
        using var reduced = Engine(withoutOne);
        Assert.True(reduced.GetRequiredService<IAuthorizationDecisionService>().Decide(new AuthorizationDecisionInput { UserId = ScenarioH, OrganizationId = OrgA, ProductId = "crm", PermissionKey = "crm.customer.read" }).Allowed);
    }

    [Fact]
    public void A_new_brand_does_not_widen_any_explicit_assignment_and_widens_every_wildcard()
    {
        var tables = Extended();
        var withBrand = tables with
        {
            Brands = [.. tables.Brands, new Brand("brand-a-new", OrgA, "Upgaming New", AmEntityStatus.Active)],
            OrganizationProductBrands = [.. tables.OrganizationProductBrands, new OrganizationProductBrand(OrgA, "tikito", "brand-a-new", AmEntityStatus.Active)]
        };
        using var provider = Engine(withBrand);
        var engine = provider.GetRequiredService<IAuthorizationDecisionService>();

        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Decide(new AuthorizationDecisionInput { UserId = TikitoOperatorOneBrandA, OrganizationId = OrgA, ProductId = "tikito", PermissionKey = "tikito.ticket.read", TargetType = "Brand", TargetId = "brand-a-new" }).Reason);
        Assert.Equal(DecisionReasonCodes.TargetOutsideScope, engine.Decide(new AuthorizationDecisionInput { UserId = TikitoOperatorManyBrandsA, OrganizationId = OrgA, ProductId = "tikito", PermissionKey = "tikito.ticket.read", TargetType = "Brand", TargetId = "brand-a-new" }).Reason);
        Assert.True(engine.Decide(new AuthorizationDecisionInput { UserId = TikitoAdministratorA, OrganizationId = OrgA, ProductId = "tikito", PermissionKey = "tikito.ticket.read", TargetType = "Brand", TargetId = "brand-a-new" }).Allowed);
        Assert.True(engine.Decide(new AuthorizationDecisionInput { UserId = TikitoViewerA, OrganizationId = OrgA, ProductId = "tikito", PermissionKey = "tikito.ticket.read", TargetType = "Brand", TargetId = "brand-a-new" }).Allowed);
    }

    // ---- export for the deliverable (no-op unless asked) ----------------------------------------

    [Fact]
    public void The_dataset_and_its_decisions_can_be_exported_for_documentation()
    {
        var directory = Environment.GetEnvironmentVariable("NEBI_SEED_EXPORT_DIR");
        if (string.IsNullOrWhiteSpace(directory))
        {
            // Nothing to export in an ordinary run; the dataset is still composed and counted.
            Assert.True(Extended().Users.Count >= 200);
            return;
        }

        Directory.CreateDirectory(directory);
        var extended = Extended();
        File.WriteAllText(Path.Combine(directory, "extended-seed.json"), JsonSerializer.Serialize(extended, Json));
        File.WriteAllText(Path.Combine(directory, "minimal-seed.json"), JsonSerializer.Serialize(Minimal(), Json));
        File.WriteAllText(Path.Combine(directory, "people.json"), JsonSerializer.Serialize(People, Json));
        File.WriteAllText(Path.Combine(directory, "brand-plan.json"), JsonSerializer.Serialize(ExtendedBrands.Plan, Json));

        using var provider = Engine(extended);
        var engine = provider.GetRequiredService<IAuthorizationDecisionService>();
        var decisions = ExtendedSeedScenarios.All.Select(s =>
        {
            var result = engine.Decide(new AuthorizationDecisionInput { UserId = s.UserId, OrganizationId = s.OrganizationId, ProductId = s.ProductId, PermissionKey = s.PermissionKey, TargetType = s.TargetType, TargetId = s.TargetId });
            return new { s.Id, s.Title, s.UserId, s.OrganizationId, s.ProductId, s.PermissionKey, s.TargetType, s.TargetId, s.Configuration, Allowed = result.Allowed, Reason = result.Reason, Via = result.Via };
        });
        File.WriteAllText(Path.Combine(directory, "scenario-decisions.json"), JsonSerializer.Serialize(decisions, Json));

        // Effective access of every user in every organization and product they are a member of: the user access matrix.
        var products = extended.Products.Where(p => p.ProductId is "hr" or "tikito" or "chat" or "crm" or "access").Select(p => p.ProductId).ToArray();
        var access = extended.OrganizationMemberships.SelectMany(m => products.Select(product =>
        {
            var summary = engine.GetEffectivePermissions(new EffectivePermissionsInput { UserId = m.UserId, OrganizationId = m.OrganizationId, ProductId = product });
            return new { m.UserId, m.OrganizationId, ProductId = product, summary.Reason, Configured = summary.ConfiguredPermissions, Effective = summary.EffectivePermissions, Assignments = summary.Assignments.Select(a => a.AssignmentId).ToArray() };
        }));
        File.WriteAllText(Path.Combine(directory, "user-access.json"), JsonSerializer.Serialize(access, Json));

        var counts = Targets.Select(t => new { t.Entity, Minimal = t.Count(Minimal()), Extended = t.Count(extended), t.Target });
        File.WriteAllText(Path.Combine(directory, "counts.json"), JsonSerializer.Serialize(counts, Json));
    }
}
