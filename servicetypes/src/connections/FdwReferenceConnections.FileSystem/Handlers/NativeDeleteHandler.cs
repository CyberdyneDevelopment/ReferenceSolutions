using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Results;
using FdwReferenceData.FileSystem;

namespace FdwReferenceConnections.FileSystem.Handlers;

/// <summary>Deletes rows of a container's file.</summary>
[TypeOption(typeof(FileSystemNativeCommandHandlers), "Delete")]
public sealed class NativeDeleteHandler : FileSystemNativeCommandHandlerBase<FileSystemDeleteCommand>
{
    /// <summary>Initializes a new instance of the <see cref="NativeDeleteHandler"/> class.</summary>
    public NativeDeleteHandler()
        : base("Delete")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<T>> Handle<T>(FileSystemDeleteCommand command, FileSystemConnection connection, CancellationToken cancellationToken) =>
        connection.ExecuteDeleteRows<T>(command, cancellationToken);
}
