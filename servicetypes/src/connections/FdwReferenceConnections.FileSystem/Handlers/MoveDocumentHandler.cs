using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Abstractions;
using Fdw.Documents.Abstractions.Commands;
using Fdw.Results;

namespace FdwReferenceConnections.FileSystem.Handlers;

/// <summary>Moves a document.</summary>
[TypeOption(typeof(FileSystemDocumentHandlers), "Move")]
public sealed class MoveDocumentHandler : FileSystemDocumentHandlerBase<MoveCommand, DocumentInfo>
{
    /// <summary>Initializes a new instance of the <see cref="MoveDocumentHandler"/> class.</summary>
    public MoveDocumentHandler()
        : base("Move")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<DocumentInfo>> Handle(MoveCommand command, FileSystemConnection connection, CancellationToken cancellationToken) =>
        Task.FromResult(connection.Documents.Transfer(command.Source, command.Destination, command.CreateOnly, move: true));
}
