using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataSets.Endpoints;

/// <summary>Endpoint to list the component types a Graph data set's graph allows (FDW-5295): <c>GET /datasets/graph/component-types</c>.</summary>
[ExcludeFromCodeCoverage]
public class ListGraphComponentTypesEndpoint : ListGraphComponentTypesEndpointBase
{
    /// <inheritdoc />
    public ListGraphComponentTypesEndpoint(ILogger<ListGraphComponentTypesEndpoint> logger) : base(logger)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataSets");
    }
}
