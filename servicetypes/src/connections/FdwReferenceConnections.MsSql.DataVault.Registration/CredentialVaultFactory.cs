using System.Threading;
using System.Threading.Tasks;
using Fdw.Abstractions;
using Fdw.Configuration;
using Fdw.Results;
using Fdw.Services;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.DataVault;
using Fdw.Services.DataVault.Abstractions;
using Fdw.Services.DataVault.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.DataVault.Registration;

/// <summary>
/// Factory for <see cref="CredentialVault"/>. Builds it synchronously from its configuration and the connection and pepper that
/// <see cref="CredentialVaultProvider"/> resolved, as <c>MsSqlConnectionFactory</c> builds from a secret its provider resolved (FDW-8471).
/// </summary>
public sealed class CredentialVaultFactory
    : ServiceFactoryBase<IDataVault, SqlDataVaultConfiguration>, ICredentialVaultFactory
{
    private readonly ILoggerFactory? _loggerFactory;

    /// <summary>
    /// Initializes a new instance of the <see cref="CredentialVaultFactory"/> class.
    /// </summary>
    /// <param name="loggerFactory">Logger factory for creating typed loggers.</param>
    public CredentialVaultFactory(ILoggerFactory? loggerFactory = null) => _loggerFactory = loggerFactory;

    /// <inheritdoc />
    public IGenericResult<IDataVault> Create(SqlDataVaultConfiguration configuration, IDataConnection connection, byte[] pepper)
    {
        var vaultName = Identify(configuration);
        var vault = new CredentialVault(vaultName, connection, pepper, _loggerFactory?.CreateLogger<CredentialVault>());
        DataVaultLog.VaultInitialized(Logger, vaultName, configuration.ConnectionName);
        return GenericResult<IDataVault>.Success(vault);
    }

    // Why: a vault cannot be built from its configuration alone; its connection and pepper are resolved by CredentialVaultProvider and
    // handed to the Create above. This member exists because ServiceFactoryBase declares it; it fails loud (never a fallback), and the
    // base's erased and generic Create inherit that failure.

    /// <inheritdoc />
    public override IGenericResult<IDataVault> Create(SqlDataVaultConfiguration configuration)
        => GenericResult<IDataVault>.Failure(DataVaultLog.FactoryConfigurationInvalid(Logger, Identify(configuration)));

    // Why: FDW 1.x's IDataVaultFactory still extends IAsyncServiceFactory, so the member must exist while this repository builds on 1.x.
    // Nothing calls it: CredentialVaultProvider, its only caller, now resolves and calls the Create above. It answers what the
    // configuration-only Create answers. It is deleted when this repository takes FDW 2.0, which deletes IAsyncServiceFactory (FDW-8472).
    Task<IGenericResult<IDataVault>> IAsyncServiceFactory<IDataVault>.Create(IGenericConfiguration configuration, CancellationToken cancellationToken)
        => Task.FromResult(Create(configuration));

    private ILogger Logger => _loggerFactory?.CreateLogger<CredentialVaultFactory>() ?? NullLogger<CredentialVaultFactory>.Instance;

    // Why: the typed body has no independent name (SqlDataVaultConfiguration.Name is hard-wired
    // empty — it is identified by DataVaultId, the FK to its sec.DataVault domain row). Same pattern
    // as MsSqlConnectionFactory.CreateCore's `typedBody.ConnectionId.ToString()`.
    private static string Identify(SqlDataVaultConfiguration? configuration)
        => configuration?.Id.ToString() ?? DataVaultPlaceholders.NoConfiguration;
}
