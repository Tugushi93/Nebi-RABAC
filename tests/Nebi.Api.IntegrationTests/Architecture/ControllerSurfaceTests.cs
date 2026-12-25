using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace Nebi.Api.IntegrationTests.Architecture;

/// <summary>
/// The HTTP surface: one controller per Presentation library, and each one calling only its own
/// module's use cases.
/// </summary>
/// <remarks>
/// <para>
/// The product used to be a query parameter, so any route could be pointed at any product and
/// the only thing stopping it was a guard inside a shared handler. It is now the route prefix and
/// the handler types are per product, which makes "this HR route calls an HR handler" a fact the
/// compiler keeps rather than one a reviewer has to check.
/// </para>
/// <para>
/// These read the controllers through reflection rather than by starting a server, so a failure
/// names the action. That the routes actually resolve, and that the document generates, is
/// asserted over real HTTP by the scenario tests beside this one.
/// </para>
/// </remarks>
public class ControllerSurfaceTests
{
    private static readonly IReadOnlyDictionary<string, Assembly> PresentationAssemblies = new Dictionary<string, Assembly>(StringComparer.Ordinal)
    {
        ["Platform"] = typeof(Nebi.AccessManagement.Platform.Presentation.DependencyInjection).Assembly,
        ["HR"] = typeof(Nebi.AccessManagement.HR.Presentation.DependencyInjection).Assembly,
        ["CRM"] = typeof(Nebi.AccessManagement.CRM.Presentation.DependencyInjection).Assembly,
        ["Chat"] = typeof(Nebi.AccessManagement.Chat.Presentation.DependencyInjection).Assembly,
        ["Tikito"] = typeof(Nebi.AccessManagement.Tikito.Presentation.DependencyInjection).Assembly
    };

    private static readonly IReadOnlyList<Type> Controllers =
    [
        .. PresentationAssemblies.Values
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => typeof(ControllerBase).IsAssignableFrom(type) && !type.IsAbstract)
            .OrderBy(type => type.Name, StringComparer.Ordinal)
    ];

    public static TheoryData<string, string> ProductControllers => new()
    {
        { "HRController", "Nebi.AccessManagement.HR.Core" },
        { "CRMController", "Nebi.AccessManagement.CRM.Core" },
        { "ChatController", "Nebi.AccessManagement.Chat.Core" },
        { "TikitoController", "Nebi.AccessManagement.Tikito.Core" }
    };

    // ---- one controller per Presentation library -------------------------------------------------

    [Fact]
    public void There_is_exactly_one_controller_per_module()
    {
        // Not one per resource. A product surface split into HRGroupsController,
        // HRRolesController and so on is five files that have to agree about the same prefix,
        // the same actor resolution and the same error mapping.
        Assert.Equal(
            ["CRMController", "ChatController", "HRController", "PlatformController", "TikitoController"],
            Controllers.Select(type => type.Name));

        foreach (var (module, assembly) in PresentationAssemblies)
        {
            var controller = Assert.Single(Controllers, type => type.Assembly == assembly);

            Assert.Equal($"Nebi.AccessManagement.{module}.Presentation.Controllers", controller.Namespace);
        }
    }

    [Fact]
    public void No_controller_is_split_across_files()
    {
        // A partial controller is the same fragmentation with the compiler hiding it.
        Assert.All(Controllers, type => Assert.True(type.IsSealed, $"{type.Name} is not sealed."));

        foreach (var module in PresentationAssemblies.Keys)
        {
            var files = Directory
                .EnumerateFiles(Path.Combine(PresentationDirectory(module), "Controllers"), "*.cs")
                .ToArray();

            var file = Assert.Single(files);
            Assert.DoesNotContain(" partial class ", File.ReadAllText(file));
        }
    }

    // ---- a product route calls that product's use cases ------------------------------------------

    [Theory]
    [MemberData(nameof(ProductControllers))]
    public void Every_product_action_resolves_exactly_one_handler_from_its_own_Core(string controller, string coreNamespace)
    {
        var type = Controllers.Single(candidate => candidate.Name == controller);
        var offending = new List<string>();

        foreach (var action in Actions(type))
        {
            var handlers = action
                .GetParameters()
                .Where(parameter => parameter.GetCustomAttribute<FromServicesAttribute>() is not null)
                .ToArray();

            if (handlers.Length != 1)
            {
                offending.Add($"{action.Name} resolves {handlers.Length} handlers; expected exactly one.");
                continue;
            }

            var handler = handlers[0].ParameterType;

            if (handler.Namespace?.StartsWith(coreNamespace + ".Application.Features.", StringComparison.Ordinal) != true)
            {
                offending.Add($"{action.Name} calls {handler.FullName}, which is not a use case of {coreNamespace}.");
            }
        }

        Assert.True(offending.Count == 0, string.Join(" ", offending));
    }

    [Theory]
    [MemberData(nameof(ProductControllers))]
    public void No_product_action_binds_anything_from_another_module(string controller, string coreNamespace)
    {
        // Including the request bodies. A CreateGroupCommand bound from the wrong module would
        // compile, bind and silently work, and would be the one place a product could be named
        // from outside itself.
        var type = Controllers.Single(candidate => candidate.Name == controller);

        var foreign = Actions(type)
            .SelectMany(action => action.GetParameters().Select(parameter => (action.Name, parameter.ParameterType)))
            .Where(entry => entry.ParameterType.Namespace?.StartsWith("Nebi.AccessManagement.", StringComparison.Ordinal) == true)
            .Where(entry => !entry.ParameterType.Namespace!.StartsWith(coreNamespace + ".", StringComparison.Ordinal))
            .Select(entry => $"{entry.Name} binds {entry.ParameterType.FullName}")
            .ToArray();

        Assert.True(foreign.Length == 0, string.Join("; ", foreign));
    }

    // ---- the product cannot be named by the caller ------------------------------------------------

    [Theory]
    [MemberData(nameof(ProductControllers))]
    public void No_product_action_accepts_a_product_identifier(string controller, string coreNamespace)
    {
        _ = coreNamespace;

        // Not from the route, not from the query, not from the body. The product is decided by
        // which controller the request reached, and the request context record the handlers take
        // has no product field to set.
        var type = Controllers.Single(candidate => candidate.Name == controller);

        var offending = Actions(type)
            .SelectMany(action => action.GetParameters().Select(parameter => (action.Name, parameter)))
            .Where(entry => entry.parameter.GetCustomAttribute<FromServicesAttribute>() is null)
            .Where(entry => NamesAProduct(entry.parameter))
            .Select(entry => $"{entry.Name} takes {entry.parameter.Name}")
            .ToArray();

        Assert.True(offending.Length == 0, "Product identity is caller input in: " + string.Join("; ", offending));

        static bool NamesAProduct(ParameterInfo parameter)
        {
            if (string.Equals(parameter.Name, "productId", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // A body type carrying a ProductId would do the same thing one level down.
            return parameter.ParameterType.Namespace?.StartsWith("Nebi.AccessManagement.", StringComparison.Ordinal) == true
                   && parameter.ParameterType
                       .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                       .Any(property => string.Equals(property.Name, "ProductId", StringComparison.Ordinal)
                                        && property.CanWrite);
        }
    }

    // ---- a Standard RBAC product has no scope surface --------------------------------------------

    [Theory]
    [InlineData("CRMController")]
    [InlineData("ChatController")]
    public void A_Standard_RBAC_controller_exposes_no_scope_operation(string controller)
    {
        // Absent rather than present and refusing. An operation a product does not have should
        // not appear in its API at all, so a client reading the document never offers it.
        var type = Controllers.Single(candidate => candidate.Name == controller);

        Assert.DoesNotContain(Actions(type), action => action.Name.Contains("Scope", StringComparison.Ordinal));
        Assert.DoesNotContain(Templates(type), template => template.Contains("scopes", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("HRController")]
    [InlineData("TikitoController")]
    public void A_Scoped_RBAC_controller_exposes_the_three_scope_operations(string controller)
    {
        var type = Controllers.Single(candidate => candidate.Name == controller);

        Assert.Equal(
            ["ConfigureAssignmentScope", "GetAssignmentScope", "RemoveAssignmentScope"],
            Actions(type)
                .Where(action => action.Name.Contains("Scope", StringComparison.Ordinal))
                .Select(action => action.Name)
                .OrderBy(name => name, StringComparer.Ordinal));

        Assert.Equal(
            ["DELETE scopes/{assignmentId}", "GET scopes/{assignmentId}", "PUT scopes/{assignmentId}"],
            MethodsAndTemplates(type).Where(entry => entry.Contains("scopes", StringComparison.Ordinal)).OrderBy(entry => entry, StringComparer.Ordinal));
    }

    // ---- the routes and methods a product surface is supposed to have ----------------------------

    [Theory]
    [MemberData(nameof(ProductControllers))]
    public void Every_product_exposes_the_same_Standard_RBAC_surface(string controller, string coreNamespace)
    {
        _ = coreNamespace;

        // The operations every product has, with the method each one uses. A product missing one
        // of these is a product an administrative client cannot fully configure; a product that
        // answered one of them with a different verb would make the client branch per product.
        var expected = new[]
        {
            "GET groups", "GET groups/{groupId}", "POST groups", "PUT groups/{groupId}", "DELETE groups/{groupId}",
            "GET groups/{groupId}/members",
            "PUT groups/{groupId}/members/{userId}",
            "DELETE groups/{groupId}/members/{userId}",
            "GET roles", "GET roles/{roleId}", "POST roles", "PUT roles/{roleId}", "DELETE roles/{roleId}",
            "GET permissions",
            "PUT roles/{roleId}/permissions/{permissionKey}",
            "DELETE roles/{roleId}/permissions/{permissionKey}",
            "PUT groups/{groupId}/roles/{roleId}",
            "DELETE groups/{groupId}/roles/{roleId}",
            "GET users", "GET users/{userId}/access",
            "GET audit"
        };

        var type = Controllers.Single(candidate => candidate.Name == controller);
        var actual = MethodsAndTemplates(type).ToHashSet(StringComparer.Ordinal);

        Assert.All(expected, operation => Assert.Contains(operation, actual));
    }

    [Fact]
    public void The_Standard_RBAC_products_expose_exactly_the_same_operations()
    {
        // Cross-module consistency: CRM and Chat are the same product shape. A route one of them
        // has and the other lacks is a client that has to branch per product.
        var crm = MethodsAndTemplates(Controllers.Single(type => type.Name == "CRMController")).OrderBy(entry => entry, StringComparer.Ordinal);
        var chat = MethodsAndTemplates(Controllers.Single(type => type.Name == "ChatController")).OrderBy(entry => entry, StringComparer.Ordinal);

        Assert.Equal(crm, chat);
    }

    [Theory]
    [MemberData(nameof(ProductControllers))]
    public void A_product_controller_is_routed_under_its_own_prefix(string controller, string coreNamespace)
    {
        _ = coreNamespace;

        var type = Controllers.Single(candidate => candidate.Name == controller);
        var route = type.GetCustomAttribute<RouteAttribute>();

        Assert.NotNull(route);
        Assert.Equal($"api/access-management/{controller[..^"Controller".Length].ToLowerInvariant()}", route!.Template);

        // No action overrides the prefix with an absolute template, which is the one way a
        // product action could end up outside its own product.
        Assert.All(
            Templates(type),
            template => Assert.False(
                template.StartsWith('/') || template.StartsWith('~'),
                $"{controller} has an action with an absolute route: {template}"));
    }

    [Fact]
    public void Every_controller_requires_authentication()
    {
        // At the controller, so an action added without thinking about it is still protected.
        Assert.All(Controllers, type => Assert.NotNull(type.GetCustomAttribute<AuthorizeAttribute>()));
        Assert.All(Controllers.SelectMany(Actions), action => Assert.Null(action.GetCustomAttribute<AllowAnonymousAttribute>()));
    }

    // ---- no two actions claim the same method and path -------------------------------------------

    [Fact]
    public void No_two_actions_share_a_method_and_route()
    {
        // An ambiguous match is a 500 at request time, on whichever of the two routes the
        // developer did not test. Across all four controllers, because they are in four
        // assemblies now and nothing but the host sees them together.
        var all = Controllers
            .SelectMany(type => MethodsAndTemplates(type).Select(entry => FullRoute(type, entry)))
            .ToArray();

        var duplicates = all
            .GroupBy(entry => entry, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToArray();

        Assert.True(duplicates.Length == 0, "Ambiguous routes: " + string.Join(", ", duplicates));
    }

    [Fact]
    public void Every_operation_has_a_unique_name()
    {
        // The name is what a generated client calls the method, and what the OpenAPI document
        // uses as its operationId. Three products with a GetGroups each would collide on it.
        var names = Controllers
            .SelectMany(Actions)
            .SelectMany(action => action.GetCustomAttributes<HttpMethodAttribute>())
            .Select(attribute => attribute.Name)
            .ToArray();

        Assert.DoesNotContain(names, name => string.IsNullOrWhiteSpace(name));

        var duplicates = names
            .GroupBy(name => name, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToArray();

        Assert.True(duplicates.Length == 0, "Duplicate operation names: " + string.Join(", ", duplicates));
    }

    // ---- three products, three sets of same-named response types ---------------------------------

    [Fact]
    public void Same_named_response_types_of_different_products_are_distinct_types()
    {
        // GroupResponse exists four times, once per product Core. They are genuinely different
        // types, which is why the OpenAPI document needs a module-qualified schema id; this is the
        // fact that makes that necessary, asserted so it is not mistaken for duplication to remove.
        var groupResponses = new[] { "Nebi.AccessManagement.HR.Core", "Nebi.AccessManagement.CRM.Core", "Nebi.AccessManagement.Chat.Core", "Nebi.AccessManagement.Tikito.Core" }
            .Select(module => Type.GetType($"{module}.Application.Features.Groups.GroupResponse, {module}"))
            .ToArray();

        Assert.All(groupResponses, type => Assert.NotNull(type));
        Assert.Equal(4, groupResponses.Distinct().Count());
    }

    [Fact]
    public void The_Tikito_controller_offers_the_brands_HR_does_not_and_neither_changes_a_brand()
    {
        // Brands are platform-owned. Tikito reads which it may reach; nothing on a product
        // controller creates, renames or switches a brand.
        var tikito = Controllers.Single(candidate => candidate.Name == "TikitoController");
        var hr = Controllers.Single(candidate => candidate.Name == "HRController");

        Assert.Equal(["GET brands"], MethodsAndTemplates(tikito).Where(entry => entry.Contains("brands", StringComparison.Ordinal)));
        Assert.DoesNotContain(MethodsAndTemplates(hr), entry => entry.Contains("brands", StringComparison.Ordinal));
    }

    [Fact]
    public void The_platform_controller_owns_brand_existence_and_availability()
    {
        var type = Controllers.Single(candidate => candidate.Name == "PlatformController");
        var routes = MethodsAndTemplates(type).ToArray();

        Assert.Contains("GET /api/platform/organizations/{organizationId}/brands", routes);
        Assert.Contains("POST /api/platform/organizations/{organizationId}/brands", routes);
        Assert.Contains("PUT /api/platform/organizations/{organizationId}/brands/{brandId}/status", routes);
        Assert.Contains("PUT /api/platform/organizations/{organizationId}/products/{productId}/brands/{brandId}", routes);
        Assert.Contains("DELETE /api/platform/organizations/{organizationId}/products/{productId}/brands/{brandId}", routes);
    }

    [Fact]
    public void Every_controller_requires_an_administrative_session_not_merely_an_identity()
    {
        // A token issued for a business product identifies the same person, but it was issued for
        // a gateway; the administrative API refuses it before any operation is considered.
        Assert.All(
            Controllers,
            type => Assert.Equal("AccessManagementSession", type.GetCustomAttribute<AuthorizeAttribute>()!.Policy));
    }

    // ---- the platform keeps the routes a client already calls ------------------------------------

    [Fact]
    public void The_platform_controller_keeps_the_frontend_initialization_routes()
    {
        // The React client calls these. They belong to no product and must not move under a
        // product prefix.
        var type = Controllers.Single(candidate => candidate.Name == "PlatformController");
        var routes = MethodsAndTemplates(type).ToArray();

        Assert.Contains("GET /api/access-management/context", routes);
        Assert.Contains("GET /api/access-management/organizations", routes);
        Assert.Contains("GET /api/access-management/products", routes);
        Assert.Contains("GET /api/platform/organizations", routes);
        Assert.Contains("GET /api/platform/role-templates", routes);
        Assert.Contains("GET /api/platform/audit", routes);
    }

    [Fact]
    public void The_platform_controller_calls_only_platform_use_cases()
    {
        var type = Controllers.Single(candidate => candidate.Name == "PlatformController");

        var foreign = Actions(type)
            .SelectMany(action => action.GetParameters())
            .Where(parameter => parameter.GetCustomAttribute<FromServicesAttribute>() is not null)
            .Where(parameter => parameter.ParameterType.Namespace?.StartsWith(
                "Nebi.AccessManagement.Platform.Core.Application.Features.", StringComparison.Ordinal) != true)
            .Select(parameter => parameter.ParameterType.FullName)
            .ToArray();

        Assert.True(foreign.Length == 0, "Platform actions call: " + string.Join(", ", foreign));
    }

    // ---- controllers stay thin -------------------------------------------------------------------

    [Fact]
    public void No_controller_touches_the_store_or_the_configuration()
    {
        // A controller that could read the store could answer a question the handler would have
        // refused, past the administrative guard.
        var forbidden = new[] { "IAccessConfigurationStore", "IAccessConfigurationReader", "AccessConfigurationView" };

        var offending = PresentationAssemblies.Keys
            .SelectMany(module => Directory
                .EnumerateFiles(PresentationDirectory(module), "*.cs", SearchOption.AllDirectories)
                .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)))
            .Where(file => forbidden.Any(name => File.ReadAllText(file).Contains(name, StringComparison.Ordinal)))
            .Select(Path.GetFileName)
            .ToArray();

        Assert.True(offending.Length == 0, "Presentation reads configuration in: " + string.Join(", ", offending));
    }

    // ---- helpers ---------------------------------------------------------------------------------

    private static string PresentationDirectory(string module)
        => Path.Combine(ProjectGraph.Root, "src", "Modules", "AccessManagement", module, $"Nebi.AccessManagement.{module}.Presentation");

    private static IEnumerable<MethodInfo> Actions(Type controller)
        => controller
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => method.GetCustomAttributes<HttpMethodAttribute>().Any());

    private static IEnumerable<string> Templates(Type controller)
        => Actions(controller)
            .SelectMany(action => action.GetCustomAttributes<HttpMethodAttribute>())
            .Select(attribute => attribute.Template ?? string.Empty);

    /// <summary>Every action of a controller as "METHOD template".</summary>
    private static IEnumerable<string> MethodsAndTemplates(Type controller)
        => Actions(controller)
            .SelectMany(action => action.GetCustomAttributes<HttpMethodAttribute>())
            .Select(attribute =>
                string.Join("|", attribute.HttpMethods) + " " + (attribute.Template ?? string.Empty));

    /// <summary>The same, with the controller prefix applied where the template is relative.</summary>
    private static string FullRoute(Type controller, string methodAndTemplate)
    {
        var split = methodAndTemplate.IndexOf(' ', StringComparison.Ordinal);
        var method = methodAndTemplate[..split];
        var template = methodAndTemplate[(split + 1)..];

        if (template.StartsWith('/'))
        {
            return method + " " + template;
        }

        var prefix = controller.GetCustomAttribute<RouteAttribute>()?.Template ?? string.Empty;

        return method + " /" + prefix + "/" + template;
    }
}
