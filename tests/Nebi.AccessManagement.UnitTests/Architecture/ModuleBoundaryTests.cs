using Nebi.Authorization.Features.Decide;
using Nebi.Authorization.Proxy;
using Nebi.Authorization.Proxy.Middleware;
using System.Reflection;
using Nebi.AccessManagement.Core.Domain.Entities;
using Nebi.AccessManagement.Core.PublicContracts;

namespace Nebi.AccessManagement.UnitTests.Architecture;

/// <summary>
/// The module boundaries, checked rather than described.
/// </summary>
/// <remarks>
/// A modular monolith is only modular while the dependencies stay where they were drawn. Nothing
/// stops a developer adding a project reference, so the rules are asserted here: a broken
/// boundary fails a test instead of being noticed at the point where splitting the modules turns
/// out to be impossible.
/// </remarks>
public class ModuleBoundaryTests
{
    private static readonly Assembly AccessManagementCore = typeof(AccessConfigurationView).Assembly;
    private static readonly Assembly AccessManagementInfrastructure = typeof(Infrastructure.AccessManagementInfrastructureModule).Assembly;
    private static readonly Assembly AccessManagementPresentation = typeof(Presentation.AccessManagementEndpoints).Assembly;
    private static readonly Assembly Authorization = typeof(global::Nebi.Authorization.Features.Decide.IAuthorizationDecisionService).Assembly;

    [Fact]
    public void There_are_two_modules_and_Authorization_is_one_assembly()
    {
        // The evaluation engine, the gateway pipeline and the forwarder ship as one library. The
        // four-project split existed when the gateway was a separate service.
        Assert.Equal("Nebi.Authorization", Authorization.GetName().Name);

        Assert.Equal(
            Authorization,
            typeof(global::Nebi.Authorization.Proxy.AuthorizationHandler).Assembly);

        Assert.Equal(
            Authorization,
            typeof(global::Nebi.Authorization.Proxy.Middleware.ProxyAuthorizationMiddleware).Assembly);
    }

    [Fact]
    public void AccessManagement_Core_does_not_reference_Presentation_or_Infrastructure()
    {
        // The dependency direction is Presentation -> Core and Infrastructure -> Core. A Core
        // that reached back would make the layering decorative.
        AssertNoReferenceMatching(AccessManagementCore, "Nebi.AccessManagement.Presentation");
        AssertNoReferenceMatching(AccessManagementCore, "Nebi.AccessManagement.Infrastructure");
    }

    [Fact]
    public void AccessManagement_Core_knows_nothing_about_Authorization()
    {
        // The control plane calls the data plane to authorise its own operations, but that call
        // is made from Infrastructure through a port, not from the use cases.
        AssertNoReferenceMatching(AccessManagementCore, "Nebi.Authorization");
    }

    [Fact]
    public void Authorization_reaches_AccessManagement_only_through_its_public_contract()
    {
        // The one edge from Authorization into AccessManagement goes to Core, where the public
        // read contract lives. The store, the use cases and the endpoints are out of reach.
        Assert.Contains(
            Authorization.GetReferencedAssemblies(),
            reference => reference.Name == AccessManagementCore.GetName().Name);

        AssertNoReferenceMatching(Authorization, "Nebi.AccessManagement.Infrastructure");
        AssertNoReferenceMatching(Authorization, "Nebi.AccessManagement.Presentation");
    }

    [Fact]
    public void The_module_dependency_graph_is_acyclic()
    {
        // Authorization -> AccessManagement.Core, and AccessManagement.Infrastructure ->
        // Authorization. AccessManagement.Core references neither, so the two edges cannot close
        // a loop.
        Assert.Contains(
            AccessManagementInfrastructure.GetReferencedAssemblies(),
            reference => reference.Name == Authorization.GetName().Name);

        AssertNoReferenceMatching(AccessManagementCore, "Nebi.Authorization");
        AssertNoReferenceMatching(Authorization, "Nebi.AccessManagement.Infrastructure");
    }

    [Fact]
    public void Neither_module_references_the_host()
    {
        // The composition root wires modules. A module reaching back into it would make the
        // modules unusable in any other host, including a test one.
        foreach (var assembly in new[]
                 {
                     AccessManagementCore,
                     AccessManagementInfrastructure,
                     AccessManagementPresentation,
                     Authorization
                 })
        {
            AssertNoReferenceMatching(assembly, "Nebi.Api");
        }
    }

    [Fact]
    public void The_Authorization_module_cannot_write_access_configuration()
    {
        // The public read contract has no write surface at all. Authorization reads configuration
        // and never modifies it, and that is enforced by the shape of the contract rather than by
        // a convention.
        var members = typeof(IAccessConfigurationReader).GetMethods();

        Assert.Single(members);
        Assert.Equal(nameof(IAccessConfigurationReader.GetCurrent), members[0].Name);
    }

    [Fact]
    public void The_store_is_not_visible_outside_its_own_module()
    {
        // Nothing outside AccessManagement.Infrastructure can obtain the store type, so nothing
        // outside it can commit a change.
        var storeType = AccessManagementInfrastructure
            .GetType("Nebi.AccessManagement.Infrastructure.Persistence.InMemoryAccessConfigurationStore");

        Assert.NotNull(storeType);
        Assert.False(storeType!.IsPublic);
    }

    [Theory]
    [InlineData(typeof(Group))]
    [InlineData(typeof(Role))]
    [InlineData(typeof(Permission))]
    [InlineData(typeof(GroupRole))]
    [InlineData(typeof(ScopeAssignment))]
    [InlineData(typeof(UserGroup))]
    [InlineData(typeof(Employee))]
    public void Entities_crossing_the_module_boundary_are_immutable(Type entityType)
    {
        // The read contract hands these to the other module. A settable property would mean a
        // reader holding one could change it, which is the one thing the boundary exists to stop.
        var settable = entityType
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.SetMethod is { IsPublic: true } setter && !IsInitOnly(setter))
            .Select(property => property.Name)
            .ToArray();

        Assert.True(settable.Length == 0, $"{entityType.Name} has settable properties: {string.Join(", ", settable)}.");
    }

    private static bool IsInitOnly(MethodInfo setter)
        => setter.ReturnParameter.GetRequiredCustomModifiers()
            .Any(modifier => modifier.FullName == "System.Runtime.CompilerServices.IsExternalInit");

    private static void AssertNoReferenceMatching(Assembly assembly, string fragment)
    {
        var offending = assembly
            .GetReferencedAssemblies()
            .Where(reference => reference.Name?.StartsWith(fragment, StringComparison.Ordinal) == true)
            .Select(reference => reference.Name)
            .ToArray();

        Assert.True(
            offending.Length == 0,
            $"{assembly.GetName().Name} must not reference anything matching '{fragment}', but references: " +
            string.Join(", ", offending) + ".");
    }
}
