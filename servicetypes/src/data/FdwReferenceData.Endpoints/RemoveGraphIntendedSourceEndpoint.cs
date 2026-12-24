using System.Diagnostics.CodeAnalysis;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataSets.Endpoints;

/// <summary>Remove an intended source from a Graph data set (FDW-5452): <c>DELETE /datasets/graph/{name}/intended-sources/{sourceId}</c>.</summary>
[ExcludeFromCodeCoverage]
public class RemoveGraphIntendedSourceEndpoint : RemoveGraphIntendedSourceEndpointBase
{
    /// <inheritdoc />
    public RemoveGraphIntendedSourceEndpoint(IDataSetConfigurationProvider dataSetProvider, ILogger<RemoveGraphIntendedSourceEndpoint> logger)
        : base(logger, dataSetProvider)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataSets");
    }
}
