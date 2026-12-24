using System.Diagnostics.CodeAnalysis;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataSets.Endpoints;

/// <summary>Endpoint to read a Graph data set's fields out and its graph in the shape a graph pipeline states one (FDW-5295): <c>GET /datasets/graph/{name}/graph</c>.</summary>
[ExcludeFromCodeCoverage]
public class GetGraphDataSetGraphEndpoint : GetGraphDataSetGraphEndpointBase
{
    /// <inheritdoc />
    public GetGraphDataSetGraphEndpoint(
        IDataSetConfigurationProvider dataSets, ICategoryConfigurationProvider categories, IFrameworkAuthorizationService authorization,
        ILogger<GetGraphDataSetGraphEndpoint> logger)
        : base(logger, dataSets, categories, authorization)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataSets");
    }
}
