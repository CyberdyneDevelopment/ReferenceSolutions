using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Results;
using FdwReferenceData.FileSystem;

namespace FdwReferenceConnections.FileSystem.Handlers;

/// <summary>Updates rows of a container's file.</summary>
[TypeOption(typeof(FileSystemNativeCommandHandlers), "Update")]
public sealed class NativeUpdateHandler : FileSystemNativeCommandHandlerBase<FileSystemUpdateCommand>
{
    /// <summary>Initializes a new instance of the <see cref="NativeUpdateHandler"/> class.</summary>
    public NativeUpdateHandler()
        : base("Update")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<T>> Handle<T>(FileSystemUpdateCommand command, FileSystemConnection connection, CancellationToken cancellationToken) =>
        connection.ExecuteUpdate<T>(command, cancellationToken);
}
