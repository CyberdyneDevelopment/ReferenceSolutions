using Fdw.Results;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.DataVault;
using Fdw.Services.DataVault.Abstractions;

namespace FdwReferenceConnections.MsSql.DataVault.Registration;

/// <summary>
/// The factory for the credential data vault.
/// </summary>
/// <remarks>
/// Its own type, so the container can tell this implementation's factory from every other one in
/// the domain. Registering them all under the domain's own closed generic gave each implementation
/// the same service type, and TryAdd keeps the first -- so whichever option initialised first was
/// the only one that could ever be resolved.
/// </remarks>
public interface ICredentialVaultFactory : IDataVaultFactory<IDataVault, SqlDataVaultConfiguration>
{
    /// <summary>Builds the vault from its configuration and the connection and pepper its provider resolved (FDW-8471).</summary>
    /// <param name="configuration">The vault's configuration.</param>
    /// <param name="connection">The vault's data connection, resolved by name from the host's declared connections.</param>
    /// <param name="pepper">The pepper read from the vault's secret manager; never empty.</param>
    /// <returns>The vault.</returns>
    IGenericResult<IDataVault> Create(SqlDataVaultConfiguration configuration, IDataConnection connection, byte[] pepper);
}
