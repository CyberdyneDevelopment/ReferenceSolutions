using System.Diagnostics.CodeAnalysis;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Services.Data;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Data.Endpoints;
using Fdw.Services.Data.Execution;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataSets.Endpoints;

/// <summary>Endpoint to preview the rows of a Graph data set draft that is not saved (FDW-5454): <c>POST /datasets/graph/preview</c>.</summary>
[ExcludeFromCodeCoverage]
public class PreviewGraphDataSetEndpoint : PreviewGraphDataSetEndpointBase
{
    /// <inheritdoc />
    public PreviewGraphDataSetEndpoint(
        IDataSetConfigurationProvider dataSets,
        IDataStoreConfigurationProvider dataStores,
        IDataGatewayProvider gateways,
        ILogger<PreviewGraphDataSetEndpoint> logger,
        IGraphDataSetPreview? preview = null)
        : base(logger, dataSets, dataStores, gateways, preview)
    {
    }
}
