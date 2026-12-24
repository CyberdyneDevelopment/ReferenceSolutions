using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataSets.Endpoints;

/// <summary>Endpoint to list the component types a Graph data set's graph refuses, with family and code (FDW-5455): <c>GET /datasets/graph/component-types/refused</c>.</summary>
[ExcludeFromCodeCoverage]
public class ListGraphRefusedComponentTypesEndpoint : ListGraphRefusedComponentTypesEndpointBase
{
    /// <inheritdoc />
    public ListGraphRefusedComponentTypesEndpoint(ILogger<ListGraphRefusedComponentTypesEndpoint> logger) : base(logger)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataSets");
    }
}
