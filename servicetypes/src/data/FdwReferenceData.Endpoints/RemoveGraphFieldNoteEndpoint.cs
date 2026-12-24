using System.Diagnostics.CodeAnalysis;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataSets.Endpoints;

/// <summary>Remove a note from a field out of a Graph data set (FDW-5452): <c>DELETE /datasets/graph/{name}/fields/{field}/notes/{noteId}</c>.</summary>
[ExcludeFromCodeCoverage]
public class RemoveGraphFieldNoteEndpoint : RemoveGraphFieldNoteEndpointBase
{
    /// <inheritdoc />
    public RemoveGraphFieldNoteEndpoint(IDataSetConfigurationProvider dataSetProvider, ILogger<RemoveGraphFieldNoteEndpoint> logger)
        : base(logger, dataSetProvider)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataSets");
    }
}
