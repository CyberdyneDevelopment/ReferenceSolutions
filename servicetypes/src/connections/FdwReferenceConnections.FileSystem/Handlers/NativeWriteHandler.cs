using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Results;
using FdwReferenceData.FileSystem;

namespace FdwReferenceConnections.FileSystem.Handlers;

/// <summary>Writes the rows of a container to its file.</summary>
[TypeOption(typeof(FileSystemNativeCommandHandlers), "Write")]
public sealed class NativeWriteHandler : FileSystemNativeCommandHandlerBase<FileSystemWriteCommand>
{
    /// <summary>Initializes a new instance of the <see cref="NativeWriteHandler"/> class.</summary>
    public NativeWriteHandler()
        : base("Write")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<T>> Handle<T>(FileSystemWriteCommand command, FileSystemConnection connection, CancellationToken cancellationToken) =>
        connection.ExecuteInsert<T>(command, cancellationToken);
}
