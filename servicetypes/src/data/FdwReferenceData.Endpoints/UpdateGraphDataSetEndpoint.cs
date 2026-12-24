using System.Diagnostics.CodeAnalysis;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Services.Data;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataSets.Endpoints;

/// <summary>Endpoint to update a Graph data set (FDW-5287): <c>PATCH /datasets/graph/{name}</c>.</summary>
[ExcludeFromCodeCoverage]
public class UpdateGraphDataSetEndpoint : UpdateGraphDataSetEndpointBase
{
    /// <inheritdoc />
    public UpdateGraphDataSetEndpoint(
        IDataSetConfigurationProvider dataSetProvider, ICategoryConfigurationProvider categories, IDataStoreConfigurationProvider dataStores, ILogger<UpdateGraphDataSetEndpoint> logger)
        : base(logger, dataSetProvider, categories, dataStores)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataSets");
    }
}
