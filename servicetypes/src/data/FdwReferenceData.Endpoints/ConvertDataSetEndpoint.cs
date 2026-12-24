using Microsoft.Extensions.Logging;
using Fdw.Data.DataSets.Abstractions;
using System.Diagnostics.CodeAnalysis;

using Fdw.Services.Data;
using Fdw.Services.Data.Endpoints;
using Fdw.Services.Data.Transformations;

namespace FdwReferenceDataSets.Endpoints;

/// <summary>Endpoint to convert a Simple data set to a Graph data set (FDW-6972).</summary>
[ExcludeFromCodeCoverage]
public class ConvertDataSetEndpoint : ConvertDataSetEndpointBase
{
    /// <inheritdoc />
    public ConvertDataSetEndpoint(
        IDataSetConfigurationProvider dataSetProvider,
        ICategoryConfigurationProvider categories,
        IDataStoreConfigurationProvider dataStores,
        FieldMappingTransformationResolver chains,
        ILogger<ConvertDataSetEndpoint> logger)
        : base(logger, dataSetProvider, categories, dataStores, chains) {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataSets");
    }
}
