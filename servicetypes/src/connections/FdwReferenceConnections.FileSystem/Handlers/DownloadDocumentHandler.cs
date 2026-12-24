using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Abstractions;
using Fdw.Documents.Abstractions.Commands;
using Fdw.Results;

namespace FdwReferenceConnections.FileSystem.Handlers;

/// <summary>Reads a document, whole or a range of it.</summary>
[TypeOption(typeof(FileSystemDocumentHandlers), "Download")]
public sealed class DownloadDocumentHandler : FileSystemDocumentHandlerBase<DownloadCommand, DocumentContent>
{
    /// <summary>Initializes a new instance of the <see cref="DownloadDocumentHandler"/> class.</summary>
    public DownloadDocumentHandler()
        : base("Download")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<DocumentContent>> Handle(DownloadCommand command, FileSystemConnection connection, CancellationToken cancellationToken) =>
        Task.FromResult(connection.Documents.Download(command));
}
