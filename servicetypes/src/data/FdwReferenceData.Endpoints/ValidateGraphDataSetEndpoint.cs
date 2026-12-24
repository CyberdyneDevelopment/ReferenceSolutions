using System.Diagnostics.CodeAnalysis;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Services.Data;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataSets.Endpoints;

/// <summary>Endpoint to check a Graph data set draft without saving it (FDW-5290): <c>POST /datasets/graph/validate</c>.</summary>
[ExcludeFromCodeCoverage]
public class ValidateGraphDataSetEndpoint : ValidateGraphDataSetEndpointBase
{
    /// <inheritdoc />
    public ValidateGraphDataSetEndpoint(
        IDataSetConfigurationProvider dataSets, IDataStoreConfigurationProvider dataStores, ILogger<ValidateGraphDataSetEndpoint> logger)
        : base(logger, dataSets, dataStores)
    {
    }
}
