using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Data;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataStores.Endpoints;

/// <summary>
/// Endpoint to set the paging a container of a data store states for itself (FDW-5562).
/// </summary>
[ExcludeFromCodeCoverage]
public class SetDataStoreContainerPagingEndpoint : SetDataStoreContainerPagingEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SetDataStoreContainerPagingEndpoint"/> class.
    /// </summary>
    public SetDataStoreContainerPagingEndpoint(
        IDataStoreConfigurationProvider dataStoreProvider, IConnectionConfigurationProvider connectionProvider, ILogger<SetDataStoreContainerPagingEndpoint> logger)
        : base(logger, dataStoreProvider, connectionProvider)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataStores");
    }
}
