using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core;
using Nebi.AccessManagement.Platform.Core.Application.Integrations;
using Nebi.Api.Composition;
using ScopeKind = Nebi.AccessManagement.MockData.Domain.Entities.ScopeKind;

namespace Nebi.Api.IntegrationTests.Architecture;

/// <summary>
/// The lines between the fifteen libraries, checked rather than described.
/// </summary>
/// <remarks>
/// <para>
/// A modular monolith is only modular while the dependencies stay where they were drawn, and
/// nothing stops a developer adding a project reference. The rules are asserted here against the
/// .csproj files on disk, so a broken boundary fails a test instead of being noticed on the day
/// a product has to ship without the rest.
/// </para>
/// <para>
/// This lives in the API test project because it is the one test project that already references
/// every library: it is the composition root's test suite, and the composition root is the only
/// place where all twelve are visible at once.
/// </para>
/// </remarks>
public class ProjectBoundaryTests
{
    private const string Kernel = "Nebi.AccessManagement.MockData";
    private const string Authorization = "Nebi.Authorization";
    private const string Host = "Nebi.Api";

    private static readonly ProjectGraph Graph = ProjectGraph.Load();

    private static readonly string[] Modules = ["Platform", "HR", "CRM", "Chat", "Tikito"];
    private static readonly string[] ProductModules = ["HR", "CRM", "Chat", "Tikito"];

    public static TheoryData<string> Products => new(ProductModules);

    public static TheoryData<string> AllModules => new(Modules);

    private static string Core(string module) => $"Nebi.AccessManagement.{module}.Core";

    private static string Infrastructure(string module) => $"Nebi.AccessManagement.{module}.Infrastructure";

    private static string Presentation(string module) => $"Nebi.AccessManagement.{module}.Presentation";

    // ---- the solution has exactly the libraries the architecture names ----------------------------

    [Fact]
    public void The_fifteen_libraries_and_the_host_are_present_where_the_architecture_places_them()
    {
        Assert.Equal("src/Modules/AccessManagement/Nebi.AccessManagement.MockData/Nebi.AccessManagement.MockData.csproj", Graph.PathOf(Kernel));
        Assert.Equal("src/Modules/Authorization/Nebi.Authorization/Nebi.Authorization.csproj", Graph.PathOf(Authorization));
        Assert.Equal("src/Nebi.Api/Nebi.Api.csproj", Graph.PathOf(Host));

        foreach (var module in Modules)
        {
            foreach (var project in new[] { Core(module), Infrastructure(module), Presentation(module) })
            {
                Assert.Equal($"src/Modules/AccessManagement/{module}/{project}/{project}.csproj", Graph.PathOf(project));
            }
        }
    }

    [Fact]
    public void Nothing_else_lives_under_src()
    {
        var expected = Modules
            .SelectMany(module => new[] { Core(module), Infrastructure(module), Presentation(module) })
            .Concat([Kernel, Authorization, Host])
            .OrderBy(name => name, StringComparer.Ordinal);

        var actual = Graph.ProjectNames
            .Where(project => Graph.PathOf(project).StartsWith("src/", StringComparison.Ordinal))
            .OrderBy(name => name, StringComparer.Ordinal);

        Assert.Equal(expected, actual);
    }

    // ---- layering inside every module --------------------------------------------------------------

    [Theory]
    [MemberData(nameof(AllModules))]
    public void A_Core_references_only_the_kernel(string module)
    {
        // Core is the use cases and the domain. It knows the storage boundary and nothing about
        // how it is hosted, stored or exposed.
        Assert.Equal([Kernel], Graph.ReferencesOf(Core(module)));
    }

    [Theory]
    [MemberData(nameof(AllModules))]
    public void A_Presentation_references_only_its_own_Core(string module)
    {
        // The controller calls use cases. Reaching Infrastructure would let it read the store past
        // every administrative check.
        Assert.Equal([Core(module)], Graph.ReferencesOf(Presentation(module)));
        Assert.DoesNotContain(Infrastructure(module), Graph.TransitiveClosureOf(Presentation(module)));
    }

    [Theory]
    [MemberData(nameof(AllModules))]
    public void An_Infrastructure_references_its_Core_the_kernel_and_the_engine_and_no_Presentation(string module)
    {
        // Infrastructure answers Core's ports: administrative rights and effective access come
        // from the real engine, which is why the engine is referenced here and nowhere above.
        Assert.Equal(
            new[] { Core(module), Kernel, Authorization }.OrderBy(Order).ToArray(),
            Graph.ReferencesOf(Infrastructure(module)).OrderBy(Order).ToArray());

        Assert.DoesNotContain(Presentation(module), Graph.TransitiveClosureOf(Infrastructure(module)));
    }

    // ---- no product knows another exists ------------------------------------------------------------

    [Theory]
    [MemberData(nameof(Products))]
    public void A_product_reaches_no_other_product_and_not_the_platform(string product)
    {
        // Two products that know about each other are one product in two folders, and neither can
        // be removed from a deployment, or sold, without the other.
        var closure = new[] { Core(product), Infrastructure(product), Presentation(product) }
            .SelectMany(Graph.TransitiveClosureOf)
            .ToHashSet(StringComparer.Ordinal);

        var foreign = closure
            .Where(reference => reference.StartsWith("Nebi.AccessManagement.", StringComparison.Ordinal))
            .Where(reference => reference != Kernel)
            .Where(reference => !reference.StartsWith($"Nebi.AccessManagement.{product}.", StringComparison.Ordinal))
            .OrderBy(Order)
            .ToArray();

        Assert.True(foreign.Length == 0, $"{product} reaches {string.Join(", ", foreign)}.");
    }

    [Theory]
    [MemberData(nameof(Products))]
    public void A_product_assembly_names_no_other_product_at_run_time(string product)
    {
        // The declared reference is checked above. This is the other half: nothing a product
        // actually uses resolves into another product's assembly either.
        foreach (var assembly in AssembliesOf(product))
        {
            var offending = assembly
                .GetReferencedAssemblies()
                .Select(reference => reference.Name!)
                .Where(name => Graph.IsProductModule(name))
                .Where(name => !name.StartsWith($"Nebi.AccessManagement.{product}.", StringComparison.Ordinal))
                .ToArray();

            Assert.True(offending.Length == 0, $"{assembly.GetName().Name} uses {string.Join(", ", offending)}.");
        }
    }

    [Fact]
    public void The_platform_and_the_kernel_build_without_any_product()
    {
        // What a build actually needs is the transitive closure. If no product appears in the
        // closure of the kernel, the engine or the platform, a working tree with the products
        // deleted still compiles all of them.
        foreach (var project in new[] { Kernel, Authorization, Core("Platform"), Infrastructure("Platform"), Presentation("Platform") })
        {
            var products = Graph.TransitiveClosureOf(project).Where(Graph.IsProductModule).OrderBy(Order).ToArray();

            Assert.True(products.Length == 0, $"{project} depends on product modules: {string.Join(", ", products)}.");
        }
    }

    [Fact]
    public void Only_the_host_and_the_tests_reference_a_product()
    {
        // The composition root references every product on purpose: it is the one place a
        // deployment's product list is stated. Naming the referrers here keeps the list from
        // growing unnoticed.
        var referrers = Graph.ProjectNames
            .Where(project => !Graph.IsProductModule(project))
            .Where(project => Graph.ReferencesOf(project).Any(Graph.IsProductModule))
            .OrderBy(Order)
            .ToArray();

        Assert.Equal(
            [
                "Nebi.AccessManagement.CRM.UnitTests",
                "Nebi.AccessManagement.Chat.UnitTests",
                "Nebi.AccessManagement.HR.UnitTests",
                "Nebi.AccessManagement.Tikito.UnitTests",
                "Nebi.Api",
                "Nebi.Authorization.UnitTests"
            ],
            referrers);
    }

    [Theory]
    [MemberData(nameof(Products))]
    public void A_product_test_project_references_only_its_own_product(string product)
    {
        // The unit tests of a product are part of what ships with it, so they are held to the
        // same rule as the product: no other product's source, not even to borrow a fixture.
        var closure = Graph.TransitiveClosureOf($"Nebi.AccessManagement.{product}.UnitTests");

        var foreign = closure
            .Where(Graph.IsProductModule)
            .Where(reference => !reference.StartsWith($"Nebi.AccessManagement.{product}.", StringComparison.Ordinal))
            .ToArray();

        Assert.True(foreign.Length == 0, $"{product} tests reach {string.Join(", ", foreign)}.");
    }

    // ---- the kernel and the engine --------------------------------------------------------------------

    [Fact]
    public void The_kernel_references_nothing_and_the_engine_references_only_the_kernel()
    {
        // Every other assembly points at the kernel, including the engine, so an edge out of it
        // would close a cycle as well as inverting the dependency. The engine's one edge goes to
        // the kernel, where the public read contract lives; the store and the use cases are out of
        // its reach.
        Assert.Empty(Graph.ReferencesOf(Kernel));
        Assert.Equal([Kernel], Graph.ReferencesOf(Authorization));
    }

    [Fact]
    public void The_project_reference_graph_is_acyclic()
    {
        var cycle = Graph.FindCycle();

        Assert.True(cycle is null, "Circular project reference: " + string.Join(" -> ", cycle ?? []) + ".");
    }

    [Fact]
    public void No_library_references_the_host()
    {
        // The composition root wires modules. A module reaching back into it would make the
        // modules unusable in any other host, including a test one.
        foreach (var project in Graph.ProjectNames.Where(project => project != Host && !project.EndsWith("Tests", StringComparison.Ordinal)))
        {
            Assert.DoesNotContain(Host, Graph.TransitiveClosureOf(project));
        }
    }

    [Fact]
    public void The_engine_cannot_write_access_configuration()
    {
        // The public read contract has no write surface at all, so the engine reads configuration
        // and never modifies it by the shape of the contract rather than by convention.
        var members = typeof(IAccessConfigurationReader).GetMethods();

        Assert.Single(members);
        Assert.Equal(nameof(IAccessConfigurationReader.GetCurrent), members[0].Name);
    }

    [Fact]
    public void The_store_is_not_visible_outside_the_platform_infrastructure()
    {
        // Nothing outside Platform.Infrastructure can name the store type, so nothing outside it
        // can construct one; every module commits through the port the platform registers.
        var storeType = typeof(Nebi.AccessManagement.Platform.Infrastructure.DependencyInjection).Assembly
            .GetType("Nebi.AccessManagement.Platform.Infrastructure.Persistence.InMemoryAccessConfigurationStore");

        Assert.NotNull(storeType);
        Assert.False(storeType!.IsPublic);
    }

    [Theory]
    [InlineData(typeof(Group))]
    [InlineData(typeof(Role))]
    [InlineData(typeof(Permission))]
    [InlineData(typeof(Assignment))]
    [InlineData(typeof(AssignmentScope))]
    [InlineData(typeof(GroupMembership))]
    [InlineData(typeof(Employee))]
    public void Entities_crossing_the_module_boundary_are_immutable(Type entityType)
    {
        // The read contract hands these to the engine. A settable property would mean a reader
        // holding one could change it, which is the one thing the boundary exists to stop.
        var settable = entityType
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.SetMethod is { IsPublic: true } setter && !IsInitOnly(setter))
            .Select(property => property.Name)
            .ToArray();

        Assert.True(settable.Length == 0, $"{entityType.Name} has settable properties: {string.Join(", ", settable)}.");
    }

    // ---- source-level rules the compiler does not keep --------------------------------------------------

    [Fact]
    public void No_shared_source_file_names_a_product()
    {
        // A name-level check catches coupling before it becomes a reference: a convenient
        // constant copied from a product into the platform would compile and tie the platform to
        // that product.
        var shared = new[] { Kernel, Authorization, Core("Platform"), Infrastructure("Platform"), Presentation("Platform") }
            .SelectMany(SourceFilesOf);

        var offending = shared
            .Where(file => ProductModules.Any(product => File.ReadAllText(file).Contains($"Nebi.AccessManagement.{product}", StringComparison.Ordinal)))
            .Select(file => Path.GetRelativePath(ProjectGraph.Root, file))
            .ToArray();

        Assert.True(offending.Length == 0, "Shared source files name a product: " + string.Join(", ", offending) + ".");
    }

    [Theory]
    [MemberData(nameof(Products))]
    public void A_product_Domain_does_not_depend_on_its_Application_or_on_the_web_stack(string product)
    {
        // Domain is the innermost layer. A Domain type that reached Application would make the
        // policy depend on the orchestration that applies it; one that reached ASP.NET Core or the
        // container would make the product unusable outside a web host.
        var offending = SourceFilesOf(Core(product))
            .Where(file => file.Contains($"{Path.DirectorySeparatorChar}Domain{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Select(file => new { File = file, Text = File.ReadAllText(file) })
            .Where(entry =>
                entry.Text.Contains($"{Core(product)}.Application", StringComparison.Ordinal) ||
                entry.Text.Contains("using Microsoft.AspNetCore", StringComparison.Ordinal) ||
                entry.Text.Contains("using Microsoft.Extensions.DependencyInjection", StringComparison.Ordinal))
            .Select(entry => Path.GetFileName(entry.File))
            .ToArray();

        Assert.True(offending.Length == 0, $"{product} Domain depends upwards or on the web stack: {string.Join(", ", offending)}.");
    }

    [Theory]
    [MemberData(nameof(AllModules))]
    public void A_Core_does_not_use_the_web_stack(string module)
    {
        // The use cases are plain classes. The one Microsoft.Extensions namespace a Core may name
        // is the container registration in its DependencyInjection file.
        var offending = SourceFilesOf(Core(module))
            .Where(file => Path.GetFileName(file) != "DependencyInjection.cs")
            .Select(file => new { File = file, Text = File.ReadAllText(file) })
            .Where(entry =>
                entry.Text.Contains("using Microsoft.AspNetCore", StringComparison.Ordinal) ||
                entry.Text.Contains("using Microsoft.Extensions.DependencyInjection", StringComparison.Ordinal))
            .Select(entry => Path.GetFileName(entry.File))
            .ToArray();

        Assert.True(offending.Length == 0, $"{module} Core uses the web stack in: {string.Join(", ", offending)}.");
    }

    [Theory]
    [MemberData(nameof(AllModules))]
    public void An_Application_slice_does_not_reach_into_another_slice(string module)
    {
        // Vertical slices are only independently understandable while they stay that way. What a
        // slice shares with its neighbours lives in Application/Abstractions; a slice reaching
        // directly into a sibling slice is how a use case quietly becomes two.
        var root = $"{Core(module)}.Application.Features.";
        var offending = new List<string>();

        foreach (var file in SourceFilesOf(Core(module)))
        {
            var text = File.ReadAllText(file).Replace("\r\n", "\n", StringComparison.Ordinal);
            var own = OwnNamespace(text);

            if (own is null || !own.StartsWith(root, StringComparison.Ordinal))
            {
                continue;
            }

            var ownFeature = own[root.Length..].Split('.')[0];

            offending.AddRange(text
                .Split('\n')
                .Where(line => line.StartsWith("using " + root, StringComparison.Ordinal))
                .Select(line => line["using ".Length..].TrimEnd(';'))
                .Where(used => used != own && used != root + ownFeature)
                .Select(used => $"{Path.GetFileName(file)} -> {used}"));
        }

        Assert.True(offending.Count == 0, $"{module} slices reach into one another: " + string.Join("; ", offending));
    }

    // ---- products are registered by the composition root, never by the platform ----------------------

    [Fact]
    public void Registering_the_platform_alone_registers_no_product_integration()
    {
        // What the platform knows about products is whatever the host registered. Composing it
        // alone must yield a registry that knows nothing.
        var services = new ServiceCollection();
        services.AddPlatformCore();

        using var provider = services.BuildServiceProvider();

        Assert.Empty(provider.GetServices<IProductScopeIntegration>());
        Assert.Empty(provider.GetServices<IProductCatalogContribution>());
        Assert.Empty(provider.GetServices<IAccessConfigurationSeedContribution>());
        Assert.Empty(provider.GetRequiredService<ProductIntegrationRegistry>().SupportedScopeKinds("hr"));
    }

    [Fact]
    public void The_host_registers_every_product_catalogue_and_seed_and_only_the_scoped_products_declare_a_reach()
    {
        // HR and Tikito are the Scoped RBAC products: HR over people and brands, Tikito over
        // brands alone. CRM and Chat register no scope integration because they have no data a
        // reach could be expressed over, which is a property of what they register rather than a
        // flag the platform checks.
        var services = new ServiceCollection();
        services.AddProductIntegrations();

        using var provider = services.BuildServiceProvider();

        var catalogues = provider.GetServices<IProductCatalogContribution>().ToArray();
        Assert.Equal(["chat", "crm", "hr", "tikito"], catalogues.Select(catalogue => catalogue.ProductId).OrderBy(Order));

        foreach (var catalogue in catalogues)
        {
            Assert.NotEmpty(catalogue.Permissions);
            Assert.NotEmpty(catalogue.RoleTemplates);
            Assert.All(catalogue.Permissions, permission => Assert.StartsWith(catalogue.ProductId + ".", permission.PermissionKey));
            Assert.All(catalogue.RoleTemplates, template => Assert.StartsWith("tmpl-" + catalogue.ProductId + "-", template.TemplateRoleId));
        }

        Assert.Equal(4, provider.GetServices<IAccessConfigurationSeedContribution>().Count());

        var reaches = provider.GetServices<IProductScopeIntegration>().OrderBy(reach => reach.ProductId, StringComparer.Ordinal).ToArray();
        Assert.Equal(["hr", "tikito"], reaches.Select(reach => reach.ProductId));
        Assert.Equal(Enum.GetValues<ScopeKind>().ToHashSet(), reaches[0].SupportedScopeKinds.ToHashSet());
        Assert.Equal(new HashSet<ScopeKind> { ScopeKind.Brand, ScopeKind.AllBrandsOfOrganization }, reaches[1].SupportedScopeKinds.ToHashSet());
    }

    // ---- helpers ---------------------------------------------------------------------------------------

    private static string Order(string name) => name;

    private static IEnumerable<Assembly> AssembliesOf(string product) => product switch
    {
        "HR" =>
        [
            typeof(Nebi.AccessManagement.HR.Core.DependencyInjection).Assembly,
            typeof(Nebi.AccessManagement.HR.Infrastructure.DependencyInjection).Assembly,
            typeof(Nebi.AccessManagement.HR.Presentation.DependencyInjection).Assembly
        ],
        "CRM" =>
        [
            typeof(Nebi.AccessManagement.CRM.Core.DependencyInjection).Assembly,
            typeof(Nebi.AccessManagement.CRM.Infrastructure.DependencyInjection).Assembly,
            typeof(Nebi.AccessManagement.CRM.Presentation.DependencyInjection).Assembly
        ],
        "Chat" =>
        [
            typeof(Nebi.AccessManagement.Chat.Core.DependencyInjection).Assembly,
            typeof(Nebi.AccessManagement.Chat.Infrastructure.DependencyInjection).Assembly,
            typeof(Nebi.AccessManagement.Chat.Presentation.DependencyInjection).Assembly
        ],
        "Tikito" =>
        [
            typeof(Nebi.AccessManagement.Tikito.Core.DependencyInjection).Assembly,
            typeof(Nebi.AccessManagement.Tikito.Infrastructure.DependencyInjection).Assembly,
            typeof(Nebi.AccessManagement.Tikito.Presentation.DependencyInjection).Assembly
        ],
        _ => throw new ArgumentOutOfRangeException(nameof(product), product, "No assemblies are known for this product.")
    };

    /// <summary>The .cs files of one project, excluding build output.</summary>
    internal static IEnumerable<string> SourceFilesOf(string project)
        => Directory
            .EnumerateFiles(
                Path.GetDirectoryName(Path.Combine(ProjectGraph.Root, Graph.PathOf(project)))!,
                "*.cs",
                SearchOption.AllDirectories)
            .Where(file =>
                !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal) &&
                !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    private static string? OwnNamespace(string text)
    {
        var line = text
            .Split('\n')
            .Select(candidate => candidate.Trim())
            .FirstOrDefault(candidate => candidate.StartsWith("namespace ", StringComparison.Ordinal));

        return line?["namespace ".Length..]?.TrimEnd(';');
    }

    private static bool IsInitOnly(MethodInfo setter)
        => setter.ReturnParameter.GetRequiredCustomModifiers()
            .Any(modifier => modifier.FullName == "System.Runtime.CompilerServices.IsExternalInit");
}
