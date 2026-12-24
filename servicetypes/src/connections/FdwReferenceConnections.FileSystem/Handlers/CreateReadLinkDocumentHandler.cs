using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Abstractions;
using Fdw.Documents.Abstractions.Commands;
using Fdw.Results;

namespace FdwReferenceConnections.FileSystem.Handlers;

/// <summary>Refuses: the file system connection creates no read links.</summary>
[TypeOption(typeof(FileSystemDocumentHandlers), "CreateReadLink")]
public sealed class CreateReadLinkDocumentHandler : FileSystemDocumentHandlerBase<CreateReadLinkCommand, DocumentReadLink>
{
    /// <summary>Initializes a new instance of the <see cref="CreateReadLinkDocumentHandler"/> class.</summary>
    public CreateReadLinkDocumentHandler()
        : base("CreateReadLink")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<DocumentReadLink>> Handle(CreateReadLinkCommand command, FileSystemConnection connection, CancellationToken cancellationToken) =>
        Task.FromResult(connection.Documents.ReadLinksNotSupported());
}
