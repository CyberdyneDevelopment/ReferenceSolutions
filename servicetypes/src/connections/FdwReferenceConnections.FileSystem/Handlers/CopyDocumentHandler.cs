using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Abstractions;
using Fdw.Documents.Abstractions.Commands;
using Fdw.Results;

namespace FdwReferenceConnections.FileSystem.Handlers;

/// <summary>Copies a document.</summary>
[TypeOption(typeof(FileSystemDocumentHandlers), "Copy")]
public sealed class CopyDocumentHandler : FileSystemDocumentHandlerBase<CopyCommand, DocumentInfo>
{
    /// <summary>Initializes a new instance of the <see cref="CopyDocumentHandler"/> class.</summary>
    public CopyDocumentHandler()
        : base("Copy")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<DocumentInfo>> Handle(CopyCommand command, FileSystemConnection connection, CancellationToken cancellationToken) =>
        Task.FromResult(connection.Documents.Transfer(command.Source, command.Destination, command.CreateOnly, move: false));
}
