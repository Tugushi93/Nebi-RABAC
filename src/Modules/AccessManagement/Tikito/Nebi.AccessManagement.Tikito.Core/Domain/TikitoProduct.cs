namespace Nebi.AccessManagement.Tikito.Core.Domain;

/// <summary>
/// The one fact about Tikito that every slice needs: its product identifier.
/// </summary>
/// <remarks>
/// Tikito is a Scoped RBAC product over the Brand dimension. A Tikito permission that declares
/// the dimension is exercised over one brand of the organization, and which brands an
/// assignment reaches is Tikito's own configuration; which brands exist, and which of them Tikito
/// may reach at all in an organization, is the platform's.
/// </remarks>
public static class TikitoProduct
{
    public const string Id = "tikito";
}
