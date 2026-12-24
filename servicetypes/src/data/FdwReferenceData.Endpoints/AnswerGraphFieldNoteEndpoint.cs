using System.Diagnostics.CodeAnalysis;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataSets.Endpoints;

/// <summary>Answer a note on a field out of a Graph data set (FDW-5452): <c>POST /datasets/graph/{name}/fields/{field}/notes/{noteId}/answer</c>.</summary>
[ExcludeFromCodeCoverage]
public class AnswerGraphFieldNoteEndpoint : AnswerGraphFieldNoteEndpointBase
{
    /// <inheritdoc />
    public AnswerGraphFieldNoteEndpoint(IDataSetConfigurationProvider dataSetProvider, ILogger<AnswerGraphFieldNoteEndpoint> logger)
        : base(logger, dataSetProvider)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataSets");
    }
}
