using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Abstractions;
using Fdw.Documents.Abstractions.Commands;
using Fdw.Results;

namespace FdwReferenceConnections.FileSystem.Handlers;

/// <summary>Lists the documents of a folder.</summary>
[TypeOption(typeof(FileSystemDocumentHandlers), "List")]
public sealed class ListDocumentHandler : FileSystemDocumentHandlerBase<ListCommand, DocumentPage>
{
    /// <summary>Initializes a new instance of the <see cref="ListDocumentHandler"/> class.</summary>
    public ListDocumentHandler()
        : base("List")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<DocumentPage>> Handle(ListCommand command, FileSystemConnection connection, CancellationToken cancellationToken) =>
        Task.FromResult(connection.Documents.List(command));
}
