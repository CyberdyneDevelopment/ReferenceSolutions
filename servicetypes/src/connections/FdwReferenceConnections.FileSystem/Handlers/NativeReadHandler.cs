using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Results;
using FdwReferenceData.FileSystem;

namespace FdwReferenceConnections.FileSystem.Handlers;

/// <summary>Reads the rows of a container's file.</summary>
[TypeOption(typeof(FileSystemNativeCommandHandlers), "Read")]
public sealed class NativeReadHandler : FileSystemNativeCommandHandlerBase<FileSystemReadCommand>
{
    /// <summary>Initializes a new instance of the <see cref="NativeReadHandler"/> class.</summary>
    public NativeReadHandler()
        : base("Read")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<T>> Handle<T>(FileSystemReadCommand command, FileSystemConnection connection, CancellationToken cancellationToken) =>
        connection.ExecuteRead<T>(command, cancellationToken);
}
