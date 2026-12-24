using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Results;
using FdwReferenceData.FileSystem;

namespace FdwReferenceConnections.FileSystem.Handlers;

/// <summary>Searches the rows of a container's file.</summary>
[TypeOption(typeof(FileSystemNativeCommandHandlers), "Find")]
public sealed class NativeFindHandler : FileSystemNativeCommandHandlerBase<FileSystemFindCommand>
{
    /// <summary>Initializes a new instance of the <see cref="NativeFindHandler"/> class.</summary>
    public NativeFindHandler()
        : base("Find")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<T>> Handle<T>(FileSystemFindCommand command, FileSystemConnection connection, CancellationToken cancellationToken) =>
        connection.ExecuteFind<T>(command, cancellationToken);
}
