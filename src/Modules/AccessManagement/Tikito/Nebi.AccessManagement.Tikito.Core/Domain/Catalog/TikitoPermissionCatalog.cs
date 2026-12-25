using Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.AccessManagement.Tikito.Core.Domain.Catalog;

/// <summary>
/// The permission keys Tikito checks, with the dimension each is evaluated over.
/// </summary>
/// <remarks>
/// <para>
/// <b>Development reference catalogue.</b> These keys describe a plausible ticketing product so
/// that the Brand-scoped authorization model can be built, configured and proved end to end. The
/// approved production catalogue of the real Tikito product is a product-team decision and may
/// differ; nothing here commits them to it.
/// </para>
/// <para>
/// Every ticket key, the listing included, declares the Brand dimension: a ticket belongs to a
/// brand, and a user receives ticket collections only inside their permitted brands. A per-ticket
/// key is decided over one brand (<c>POST /authz/decide</c>); the listing is a collection
/// permission resolved into the brands in reach (<c>POST /authz/resolve-scope</c>), which the
/// product filters its query by. List and read are independent keys: neither implies the other.
/// Only the report key declares no dimension.
/// </para>
/// </remarks>
public static class TikitoPermissionCatalog
{
    public const string TicketList = "tikito.ticket.list";
    public const string TicketRead = "tikito.ticket.read";
    public const string TicketCreate = "tikito.ticket.create";
    public const string TicketUpdate = "tikito.ticket.update";
    public const string TicketDelete = "tikito.ticket.delete";
    public const string TicketAssign = "tikito.ticket.assign";
    public const string TicketClose = "tikito.ticket.close";
    public const string ReportRead = "tikito.report.read";

    public static IReadOnlyList<TikitoPermissionDefinition> All { get; } =
    [
        new(TicketList, ScopeDimension.Brand, EntityStatus.Active),
        new(TicketRead, ScopeDimension.Brand, EntityStatus.Active),
        new(TicketCreate, ScopeDimension.Brand, EntityStatus.Active),
        new(TicketUpdate, ScopeDimension.Brand, EntityStatus.Active),
        new(TicketDelete, ScopeDimension.Brand, EntityStatus.Active),
        new(TicketAssign, ScopeDimension.Brand, EntityStatus.Active),
        new(TicketClose, ScopeDimension.Brand, EntityStatus.Active),
        new(ReportRead, ScopeDimension.None, EntityStatus.Active)
    ];
}
