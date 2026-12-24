using System.Diagnostics.CodeAnalysis;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataSets.Endpoints;

/// <summary>Add an intended source to a Graph data set (FDW-5452): <c>POST /datasets/graph/{name}/intended-sources</c>.</summary>
[ExcludeFromCodeCoverage]
public class AddGraphIntendedSourceEndpoint : AddGraphIntendedSourceEndpointBase
{
    /// <inheritdoc />
    public AddGraphIntendedSourceEndpoint(IDataSetConfigurationProvider dataSetProvider, ILogger<AddGraphIntendedSourceEndpoint> logger)
        : base(logger, dataSetProvider)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataSets");
    }
}
