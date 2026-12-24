using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Data.Abstractions;
using Fdw.Results;
using Fdw.Schema.Endpoints.Ddl;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Data;
using Fdw.Services.Data.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceDdl.Endpoints;

/// <summary>
/// Endpoint to generate DDL from a connection's discovered schema.
/// Route: POST /connections/{name}/generate-ddl
/// </summary>
/// <remarks>
/// Why this holds no SQL and names no engine (FDW-3714): the DDL text is the connection type's own dialect, taken by the base from the
/// connection's type, and the base builds the commands and writes the script. This endpoint says how to discover and which type the
/// connection is, nothing else.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class GenerateDdlEndpoint : GenerateDdlEndpointBase
{
    private readonly ISchemaInformationService _schema;
    private readonly IConnectionConfigurationProvider _configProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="GenerateDdlEndpoint"/> class.
    /// </summary>
    public GenerateDdlEndpoint(
        ISchemaInformationService schema,
        IConnectionConfigurationProvider configProvider,
        ILogger<GenerateDdlEndpoint>? logger = null)
        : base(logger ?? NullLogger<GenerateDdlEndpoint>.Instance)
    {
        _schema = schema;
        _configProvider = configProvider;
    }

    /// <inheritdoc/>
    protected override string PolicyName => "datastores:write";

    /// <inheritdoc/>
    protected override void OnBeforeConfiguring()
    {
        Tags("Schema");
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IStorageContainer>>> DiscoverContainers(
        string connectionName,
        DataStoreDiscoveryOptions options,
        CancellationToken ct)
        => _schema.DiscoverContainers(connectionName, options, ct);

    /// <inheritdoc/>
    protected override async Task<string?> GetConnectionType(string connectionName, CancellationToken ct)
    {
        var configured = await _configProvider.Get(connectionName, ct).ConfigureAwait(false);

        // Why null is the answer for a connection with no configuration: the base refuses it by name, never with another engine's text.
        return configured.IsSuccess ? configured.Value?.Implementation : null;
    }
}
