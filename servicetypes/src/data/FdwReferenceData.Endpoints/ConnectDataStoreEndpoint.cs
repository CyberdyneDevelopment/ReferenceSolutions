using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Data;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataStores.Endpoints;

/// <summary>
/// Endpoint to give an abstract data store a connection, which makes it real in place (FDW-8723).
/// </summary>
[ExcludeFromCodeCoverage]
public class ConnectDataStoreEndpoint : ConnectDataStoreEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ConnectDataStoreEndpoint"/> class.
    /// </summary>
    public ConnectDataStoreEndpoint(
        IDataStoreConfigurationProvider dataStoreProvider, IConnectionConfigurationProvider connectionProvider, ILogger<ConnectDataStoreEndpoint> logger)
        : base(logger, dataStoreProvider, connectionProvider)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataStores");
    }
}
