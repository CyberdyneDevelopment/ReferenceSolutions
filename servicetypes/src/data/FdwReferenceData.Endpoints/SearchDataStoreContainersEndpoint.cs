using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataStores.Endpoints;

/// <summary>
/// Endpoint to find the containers of a data store across all of its paths, one page at a time (FDW-1194).
/// </summary>
[ExcludeFromCodeCoverage]
public class SearchDataStoreContainersEndpoint : SearchDataStoreContainersEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="SearchDataStoreContainersEndpoint"/> class.</summary>
    public SearchDataStoreContainersEndpoint(
        IDataStoreConfigurationProvider dataStoreProvider, IDataStoreContainerPages containers, ILogger<SearchDataStoreContainersEndpoint> logger)
        : base(logger, dataStoreProvider, containers)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataStores");
    }
}
