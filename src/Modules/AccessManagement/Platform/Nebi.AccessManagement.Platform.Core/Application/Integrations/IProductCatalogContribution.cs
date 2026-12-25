using Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.AccessManagement.Platform.Core.Application.Integrations;

/// <summary>
/// What a product brings to the platform's catalogue.
/// </summary>
/// <remarks>
/// <para>
/// The platform owns the catalogue: how permissions are stored, validated, attached to roles and
/// evaluated, and how a Default Role is provisioned from a template. It does not own the contents
/// for any particular product. Which keys HR checks, what each one is scoped by, and which
/// templates HR ships with are product facts, and this is how a product states them.
/// </para>
/// <para>
/// Stating them is not the same as provisioning them. The configuration a deployment starts from
/// is supplied by the store; what this contract adds is a product's own declaration of what must
/// be there, which <see cref="ProductIntegrationStartupValidator"/> checks at startup. A product
/// enabled with half its catalogue missing is a misconfiguration, and it is better found when the
/// host starts than when an administrator cannot attach a permission.
/// </para>
/// </remarks>
public interface IProductCatalogContribution
{
    string ProductId { get; }

    IReadOnlyList<ProductPermissionDefinition> Permissions { get; }

    IReadOnlyList<ProductRoleTemplateDefinition> RoleTemplates { get; }
}

/// <param name="TargetDimension">
/// What the key is evaluated over. A key declaring anything other than
/// <see cref="ScopeDimension.None"/> needs a scope row of that dimension on an assignment that
/// carries it before it can be used.
/// </param>
public sealed record ProductPermissionDefinition(
    string PermissionKey,
    ScopeDimension TargetDimension,
    EntityStatus Status);

public sealed record ProductRoleTemplateDefinition(
    string TemplateRoleId,
    string Name,
    IReadOnlyList<string> PermissionKeys);
