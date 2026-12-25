using static Nebi.AccessManagement.Tikito.Core.Domain.Catalog.TikitoPermissionCatalog;

namespace Nebi.AccessManagement.Tikito.Core.Domain.Catalog;

/// <summary>
/// The Default Role templates Tikito ships. Enabling Tikito for an organization provisions one
/// role per template in that organization; each copy is then that organization's own.
/// </summary>
/// <remarks>
/// Development reference templates, like the catalogue they draw on. A role grants keys and
/// nothing else: a Tikito Manager reaches no ticket until an administrator configures which
/// brands the assignment reaches.
/// </remarks>
public static class TikitoDefaultRoleTemplates
{
    public const string Viewer = "tmpl-tikito-viewer";
    public const string Operator = "tmpl-tikito-operator";
    public const string Manager = "tmpl-tikito-manager";
    public const string Administrator = "tmpl-tikito-administrator";

    public static IReadOnlyList<TikitoRoleTemplateDefinition> All { get; } =
    [
        new(
            Viewer,
            "Tikito Viewer",
            [
                TicketList,
                TicketRead
            ]),
        new(
            Operator,
            "Tikito Operator",
            [
                TicketList,
                TicketRead,
                TicketCreate,
                TicketUpdate,
                TicketAssign
            ]),
        new(
            Manager,
            "Tikito Manager",
            [
                TicketList,
                TicketRead,
                TicketCreate,
                TicketUpdate,
                TicketAssign,
                TicketClose,
                ReportRead
            ]),
        new(
            Administrator,
            "Tikito Administrator",
            [
                TicketList,
                TicketRead,
                TicketCreate,
                TicketUpdate,
                TicketDelete,
                TicketAssign,
                TicketClose,
                ReportRead
            ])
    ];
}
