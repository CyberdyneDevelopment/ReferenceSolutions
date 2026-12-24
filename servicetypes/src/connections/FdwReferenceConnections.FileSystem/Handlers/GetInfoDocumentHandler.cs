using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Abstractions;
using Fdw.Documents.Abstractions.Commands;
using Fdw.Results;

namespace FdwReferenceConnections.FileSystem.Handlers;

/// <summary>Reads what is known of a document.</summary>
[TypeOption(typeof(FileSystemDocumentHandlers), "GetInfo")]
public sealed class GetInfoDocumentHandler : FileSystemDocumentHandlerBase<GetInfoCommand, DocumentInfo>
{
    /// <summary>Initializes a new instance of the <see cref="GetInfoDocumentHandler"/> class.</summary>
    public GetInfoDocumentHandler()
        : base("GetInfo")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<DocumentInfo>> Handle(GetInfoCommand command, FileSystemConnection connection, CancellationToken cancellationToken) =>
        Task.FromResult(connection.Documents.GetInfo(command.Path));
}
