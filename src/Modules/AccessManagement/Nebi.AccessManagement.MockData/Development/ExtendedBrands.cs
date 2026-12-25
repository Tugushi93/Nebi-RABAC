using Nebi.AccessManagement.MockData.Domain.Entities;
using static Nebi.AccessManagement.MockData.Development.ExtendedDirectory;

namespace Nebi.AccessManagement.MockData.Development;

/// <summary>
/// The brands of the <see cref="SeedProfile.Extended"/> dataset. Brands are platform-owned
/// (created, renamed, switched on or off by the platform tier); which products a brand is
/// available in is each product's own <c>OrganizationProductBrand</c> row, so the availability
/// plan is declared here once and each product's extended seed reads its own column of it.
/// </summary>
/// <remarks>
/// The Minimal brands (brand-a-1, brand-a-2, brand-b-1) are not repeated. Identifiers are fixed.
/// </remarks>
public static class ExtendedBrands
{
    /// <summary>Availability of one brand in one product: an active row, a disabled row, or no row at all.</summary>
    public enum Availability
    {
        /// <summary>No OrganizationProductBrand row: the product was never given the brand.</summary>
        None = 0,
        Enabled = 1,
        Disabled = 2
    }

    public sealed record BrandPlan(
        string BrandId,
        string OrganizationId,
        string Name,
        EntityStatus Status,
        Availability Tikito,
        Availability Hr);

    private const Availability E = Availability.Enabled;
    private const Availability D = Availability.Disabled;
    private const Availability N = Availability.None;

    // org-a
    public const string BrandA3 = "brand-a-3";   // Upgaming Casino — Tikito + HR
    public const string BrandA4 = "brand-a-4";   // Upgaming Sport — Tikito only
    public const string BrandA5 = "brand-a-5";   // Upgaming Poker — Tikito only
    public const string BrandA6 = "brand-a-6";   // Upgaming Live — disabled brand (retained rows)
    public const string BrandA7 = "brand-a-7";   // Upgaming Lotto — disabled for Tikito only, available in HR
    public const string BrandA8 = "brand-a-8";   // Upgaming Labs — not linked to any product
    public const string BrandA9 = "brand-a-9";   // Upgaming Partners — HR only (never given to Tikito)
    // org-b
    public const string BrandB2 = "brand-b-2";
    public const string BrandB3 = "brand-b-3";
    public const string BrandB4 = "brand-b-4";   // disabled brand
    public const string BrandB5 = "brand-b-5";   // Tikito disabled, HR enabled
    public const string BrandB6 = "brand-b-6";   // no product
    // org-az (no HR subscription: HR availability is None everywhere)
    public const string BrandAz1 = "brand-az-1";
    public const string BrandAz2 = "brand-az-2";
    public const string BrandAz3 = "brand-az-3";
    public const string BrandAz4 = "brand-az-4";
    public const string BrandAz5 = "brand-az-5"; // disabled brand
    public const string BrandAz6 = "brand-az-6"; // Tikito disabled
    public const string BrandAz7 = "brand-az-7"; // no product
    public const string BrandAz8 = "brand-az-8";
    // org-tr
    public const string BrandTr1 = "brand-tr-1";
    public const string BrandTr2 = "brand-tr-2";
    public const string BrandTr3 = "brand-tr-3";
    public const string BrandTr4 = "brand-tr-4"; // disabled brand
    public const string BrandTr5 = "brand-tr-5"; // HR only
    public const string BrandTr6 = "brand-tr-6";
    // org-am (no Tikito subscription)
    public const string BrandAm1 = "brand-am-1"; // HR only
    public const string BrandAm2 = "brand-am-2"; // no product
    // org-c (disabled organization, retained)
    public const string BrandC1 = "brand-c-1";
    public const string BrandC2 = "brand-c-2";   // disabled brand

    public static IReadOnlyList<BrandPlan> Plan { get; } =
    [
        new(BrandA3, OrgA, "Upgaming Casino", EntityStatus.Active, E, E),
        new(BrandA4, OrgA, "Upgaming Sport", EntityStatus.Active, E, N),
        new(BrandA5, OrgA, "Upgaming Poker", EntityStatus.Active, E, N),
        new(BrandA6, OrgA, "Upgaming Live", EntityStatus.Disabled, E, E),
        new(BrandA7, OrgA, "Upgaming Lotto", EntityStatus.Active, D, E),
        new(BrandA8, OrgA, "Upgaming Labs", EntityStatus.Active, N, N),
        new(BrandA9, OrgA, "Upgaming Partners", EntityStatus.Active, N, E),

        new(BrandB2, OrgB, "Upgaming DE", EntityStatus.Active, E, E),
        new(BrandB3, OrgB, "Upgaming FR", EntityStatus.Active, E, N),
        new(BrandB4, OrgB, "Upgaming IT", EntityStatus.Disabled, E, N),
        new(BrandB5, OrgB, "Upgaming ES", EntityStatus.Active, D, E),
        new(BrandB6, OrgB, "Upgaming Nordics", EntityStatus.Active, N, N),

        new(BrandAz1, OrgAzerbaijan, "Caspian Bet", EntityStatus.Active, E, N),
        new(BrandAz2, OrgAzerbaijan, "Caspian Casino", EntityStatus.Active, E, N),
        new(BrandAz3, OrgAzerbaijan, "Caspian Sport", EntityStatus.Active, E, N),
        new(BrandAz4, OrgAzerbaijan, "Caspian Mobile", EntityStatus.Active, E, N),
        new(BrandAz5, OrgAzerbaijan, "Caspian Live", EntityStatus.Disabled, E, N),
        new(BrandAz6, OrgAzerbaijan, "Caspian Lotto", EntityStatus.Active, D, N),
        new(BrandAz7, OrgAzerbaijan, "Caspian Labs", EntityStatus.Active, N, N),
        new(BrandAz8, OrgAzerbaijan, "Caspian Partners", EntityStatus.Active, E, N),

        new(BrandTr1, OrgTurkey, "Anadolu Bet", EntityStatus.Active, E, E),
        new(BrandTr2, OrgTurkey, "Anadolu Casino", EntityStatus.Active, E, N),
        new(BrandTr3, OrgTurkey, "Anadolu Sport", EntityStatus.Active, E, N),
        new(BrandTr4, OrgTurkey, "Anadolu Live", EntityStatus.Disabled, E, E),
        new(BrandTr5, OrgTurkey, "Anadolu Partners", EntityStatus.Active, N, E),
        new(BrandTr6, OrgTurkey, "Anadolu Mobile", EntityStatus.Active, E, N),

        new(BrandAm1, OrgArmenia, "Ararat Partners", EntityStatus.Active, N, E),
        new(BrandAm2, OrgArmenia, "Ararat Labs", EntityStatus.Active, N, N),

        new(BrandC1, OrgArchive, "Archive Bet", EntityStatus.Active, E, E),
        new(BrandC2, OrgArchive, "Archive Casino", EntityStatus.Disabled, E, N)
    ];

    public static IReadOnlyList<Brand> Brands => [.. Plan.Select(brand => new Brand(brand.BrandId, brand.OrganizationId, brand.Name, brand.Status))];

    /// <summary>The availability rows one product contributes, read from its column of the plan.</summary>
    public static IReadOnlyList<OrganizationProductBrand> AvailabilityRows(string productId, Func<BrandPlan, Availability> column)
        => [.. Plan
            .Where(brand => column(brand) != Availability.None)
            .Select(brand => new OrganizationProductBrand(brand.OrganizationId, productId, brand.BrandId,
                column(brand) == Availability.Enabled ? EntityStatus.Active : EntityStatus.Disabled))];
}
