using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.PublicContracts;

namespace Nebi.AccessManagement.Platform.Core.Application.Integrations;

/// <summary>
/// Checks at startup that every product the configuration enables is actually registered.
/// </summary>
/// <remarks>
/// <para>
/// A product is two things that have to agree: rows in the access configuration, and a module
/// registered in the composition root. Nothing previously checked that they did. A
/// <see cref="AuthorizationMode.ScopedRbac"/> product whose module was left unregistered looked
/// completely healthy — until an administrator tried to configure a reach and got a validation
/// error, or worse, until every scope-bearing decision in it quietly answered
/// <c>no_scope_row</c>. That is a Scoped RBAC product behaving as a Standard RBAC one, which is a
/// silent downgrade of an access rule.
/// </para>
/// <para>
/// Failing at startup instead makes the misconfiguration impossible to miss and impossible to
/// serve traffic with. The check is deliberately narrow: it looks only at products the
/// configuration says an organization may actually use, because a product sitting unused in the
/// catalogue is not a misconfiguration.
/// </para>
/// </remarks>
public sealed class ProductIntegrationStartupValidator
{
    private readonly IAccessConfigurationReader _reader;
    private readonly ProductIntegrationRegistry _integrations;
    private readonly IReadOnlyList<IProductCatalogContribution> _catalogs;

    public ProductIntegrationStartupValidator(
        IAccessConfigurationReader reader,
        ProductIntegrationRegistry integrations,
        IEnumerable<IProductCatalogContribution> catalogs)
    {
        ArgumentNullException.ThrowIfNull(catalogs);

        _reader = reader;
        _integrations = integrations;
        _catalogs = [.. catalogs];
    }

    /// <exception cref="InvalidOperationException">
    /// The configuration and the registered modules disagree. The message names every problem at
    /// once rather than the first, so one restart is enough to see all of them.
    /// </exception>
    public void Validate()
    {
        var view = _reader.GetCurrent();
        var problems = new List<string>();

        foreach (var product in view.Products)
        {
            if (product.Status != EntityStatus.Active)
            {
                continue;
            }

            // Only products an organization may actually use. A catalogued product nobody has
            // been given is not a misconfiguration.
            var enabledSomewhere = view.Organizations.Any(organization =>
                view.IsProductEnabledForOrganization(organization.OrganizationId, product.ProductId));

            if (!enabledSomewhere)
            {
                continue;
            }

            if (product.AuthorizationMode == AuthorizationMode.ScopedRbac &&
                _integrations.SupportedScopeKinds(product.ProductId).Count == 0)
            {
                problems.Add(
                    $"Product '{product.ProductId}' declares {nameof(AuthorizationMode.ScopedRbac)} and is enabled " +
                    "for at least one organization, but no scope integration is registered for it. Register the " +
                    "product module in the composition root. Without it no reach can be configured and every " +
                    "scope-bearing decision in the product would be denied with no_scope_row.");
            }
        }

        // The other direction: a product module that was registered declares a catalogue, and the
        // configuration has to contain it. A half-present catalogue is how an administrator ends
        // up unable to attach a permission that the product's own documentation promises.
        foreach (var catalog in _catalogs)
        {
            foreach (var permission in catalog.Permissions)
            {
                if (view.FindPermission(permission.PermissionKey) is null)
                {
                    problems.Add(
                        $"Product '{catalog.ProductId}' declares permission '{permission.PermissionKey}', " +
                        "which is not in the access configuration.");
                }
            }

            foreach (var template in catalog.RoleTemplates)
            {
                if (view.FindRoleTemplate(template.TemplateRoleId) is null)
                {
                    problems.Add(
                        $"Product '{catalog.ProductId}' declares Default Role template " +
                        $"'{template.TemplateRoleId}', which is not in the access configuration.");
                }
            }
        }

        if (problems.Count > 0)
        {
            throw new InvalidOperationException(
                "The access configuration and the registered product modules disagree:" +
                Environment.NewLine +
                string.Join(Environment.NewLine, problems.Select(problem => "  - " + problem)));
        }
    }
}
