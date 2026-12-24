using System.Diagnostics.CodeAnalysis;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataSets.Endpoints;

/// <summary>Add a note to a field out of a Graph data set (FDW-5452): <c>POST /datasets/graph/{name}/fields/{field}/notes</c>.</summary>
[ExcludeFromCodeCoverage]
public class AddGraphFieldNoteEndpoint : AddGraphFieldNoteEndpointBase
{
    /// <inheritdoc />
    public AddGraphFieldNoteEndpoint(IDataSetConfigurationProvider dataSetProvider, ILogger<AddGraphFieldNoteEndpoint> logger)
        : base(logger, dataSetProvider)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataSets");
    }
}
