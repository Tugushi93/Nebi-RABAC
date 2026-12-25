using Nebi.AccessManagement.MockData.PublicContracts;

namespace Nebi.AccessManagement.Platform.Core.Application.Integrations;

/// <summary>
/// The rows a product brings to the development and testing configuration.
/// </summary>
/// <remarks>
/// <para>
/// The seed used to be one literal with every product's rows interleaved table by table. A
/// product that owns its configuration owns its seed rows too, so each module states its own
/// here and the platform concatenates whatever modules the host registered. The platform never
/// names a product; a product that is not registered contributes nothing.
/// </para>
/// <para>
/// A contribution is a partial <see cref="AccessConfigurationTables"/>: only the tables the
/// product has rows in are filled, and the revision is ignored. Reusing the public table shape
/// means there is nothing to map, and nothing a product can say in its seed that it could not say
/// in the live configuration.
/// </para>
/// <para>
/// Development data only. A production deployment starts from a real store, not from here.
/// </para>
/// </remarks>
public interface IAccessConfigurationSeedContribution
{
    AccessConfigurationTables Tables { get; }
}
