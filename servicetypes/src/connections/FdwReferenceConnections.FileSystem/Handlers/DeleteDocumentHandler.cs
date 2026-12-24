using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Abstractions;
using Fdw.Documents.Abstractions.Commands;
using Fdw.Results;

namespace FdwReferenceConnections.FileSystem.Handlers;

/// <summary>Deletes a document.</summary>
[TypeOption(typeof(FileSystemDocumentHandlers), "Delete")]
public sealed class DeleteDocumentHandler : FileSystemDocumentHandlerBase<DeleteCommand, bool>
{
    /// <summary>Initializes a new instance of the <see cref="DeleteDocumentHandler"/> class.</summary>
    public DeleteDocumentHandler()
        : base("Delete")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<bool>> Handle(DeleteCommand command, FileSystemConnection connection, CancellationToken cancellationToken) =>
        Task.FromResult(connection.Documents.Delete(command.Path));
}
