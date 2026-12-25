namespace Nebi.AccessManagement.MockData.Development;

/// <summary>
/// Which development dataset the in-memory store starts from.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Minimal"/> is the stable fixture every existing unit, integration and business test
/// is written against: two organizations, a handful of named users, one HR directory. It must not
/// grow, because hundreds of assertions name its identifiers and count its rows.
/// </para>
/// <para>
/// <see cref="Extended"/> is <see cref="Minimal"/> plus the realistic multi-organization dataset
/// used for Swagger, the React Access Manager and business demonstrations. Every identifier of the
/// Minimal profile is preserved unchanged inside Extended, so anything that works against Minimal
/// works against Extended too; the reverse is not promised.
/// </para>
/// <para>
/// Both profiles are deterministic: no random identifiers, no clock. Composing a profile twice
/// yields structurally identical tables.
/// </para>
/// </remarks>
public enum SeedProfile
{
    Minimal = 1,
    Extended = 2
}

/// <summary>
/// The <c>Seed</c> configuration section: <c>Seed:Profile = Minimal | Extended</c>.
/// Absent or unrecognised means <see cref="SeedProfile.Minimal"/>, so a host that says nothing
/// starts from the small, well-known fixture.
/// </summary>
public sealed class SeedProfileOptions
{
    public const string SectionName = "Seed";

    public string? Profile { get; set; }

    public SeedProfile Resolve()
        => Enum.TryParse<SeedProfile>(Profile, ignoreCase: true, out var profile) ? profile : SeedProfile.Minimal;

    /// <summary>Reads the profile from a flat configuration value, for composition roots without options binding.</summary>
    public static SeedProfile Parse(string? value)
        => new SeedProfileOptions { Profile = value }.Resolve();
}
