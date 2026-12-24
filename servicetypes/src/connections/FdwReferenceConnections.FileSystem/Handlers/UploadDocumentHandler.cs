using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Abstractions;
using Fdw.Documents.Abstractions.Commands;
using Fdw.Results;

namespace FdwReferenceConnections.FileSystem.Handlers;

/// <summary>Stores a document in a file below the root.</summary>
[TypeOption(typeof(FileSystemDocumentHandlers), "Upload")]
public sealed class UploadDocumentHandler : FileSystemDocumentHandlerBase<UploadCommand, DocumentInfo>
{
    /// <summary>Initializes a new instance of the <see cref="UploadDocumentHandler"/> class.</summary>
    public UploadDocumentHandler()
        : base("Upload")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<DocumentInfo>> Handle(UploadCommand command, FileSystemConnection connection, CancellationToken cancellationToken) =>
        connection.Documents.Upload(command, cancellationToken);
}
