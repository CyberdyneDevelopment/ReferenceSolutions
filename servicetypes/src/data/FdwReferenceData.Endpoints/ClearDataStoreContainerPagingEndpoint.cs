using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataStores.Endpoints;

/// <summary>
/// Endpoint to return a container of a data store to its connection's paging (FDW-5562).
/// </summary>
[ExcludeFromCodeCoverage]
public class ClearDataStoreContainerPagingEndpoint : ClearDataStoreContainerPagingEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ClearDataStoreContainerPagingEndpoint"/> class.
    /// </summary>
    public ClearDataStoreContainerPagingEndpoint(IDataStoreConfigurationProvider dataStoreProvider, ILogger<ClearDataStoreContainerPagingEndpoint> logger)
        : base(logger, dataStoreProvider)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataStores");
    }
}
