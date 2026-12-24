using Microsoft.Extensions.Logging;
using Fdw.Data.DataSets.Abstractions;
using System.Diagnostics.CodeAnalysis;

using Fdw.Services.Data;
using Fdw.Services.Data.Endpoints;

namespace FdwReferenceDataSets.Endpoints;

/// <summary>Endpoint to update a DataSet.</summary>
[ExcludeFromCodeCoverage]
public class UpdateDataSetEndpoint : UpdateDataSetEndpointBase
{
    /// <inheritdoc />
    public UpdateDataSetEndpoint(
        IDataSetConfigurationProvider dataSetProvider,
        ICategoryConfigurationProvider categories,
        IDataStoreConfigurationProvider dataStores,
        ILogger<UpdateDataSetEndpoint> logger)
        : base(logger, dataSetProvider, categories, dataStores) {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataSets");
    }
}
