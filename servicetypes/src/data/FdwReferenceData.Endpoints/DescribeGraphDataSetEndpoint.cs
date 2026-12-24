using System.Diagnostics.CodeAnalysis;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Data.Transformations.Configuration;
using Fdw.Services.Data;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataSets.Endpoints;

/// <summary>Endpoint to describe the fields at every node of a Graph data set draft (FDW-5504): <c>POST /datasets/graph/describe</c>.</summary>
[ExcludeFromCodeCoverage]
public class DescribeGraphDataSetEndpoint : DescribeGraphDataSetEndpointBase
{
    /// <inheritdoc />
    public DescribeGraphDataSetEndpoint(
        IDataSetConfigurationProvider dataSets,
        IDataStoreConfigurationProvider dataStores,
        ITransformationConfigurationProvider transformations,
        ILogger<DescribeGraphDataSetEndpoint> logger)
        : base(logger, dataSets, dataStores, transformations)
    {
    }
}
