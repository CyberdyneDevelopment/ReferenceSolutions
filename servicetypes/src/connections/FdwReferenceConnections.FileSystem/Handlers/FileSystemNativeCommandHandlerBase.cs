using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections;
using Fdw.Results;
using FdwReferenceData.FileSystem;

namespace FdwReferenceConnections.FileSystem.Handlers;

/// <summary>
/// The type the native handler collection is built on: one concrete base every handler shares, carrying the Id and Name the collection
/// indexes by (the command type it carries out). Handlers are generic over their command, so that form cannot be the collection's base.
/// </summary>
[ExcludeFromCodeCoverage]
public abstract class FileSystemNativeCommandHandlerBase : TypeOptionBase<FileSystemNativeCommandHandlerBase>, IFileSystemNativeCommandHandler
{
    /// <summary>Initializes the handler with the identity the collection indexes it by.</summary>
    /// <param name="name">The command type name, as the command names itself (for example <c>Read</c>).</param>
    protected FileSystemNativeCommandHandlerBase(string name)
        : base(name)
    {
    }

    /// <inheritdoc/>
    public abstract Task<IGenericResult<T>> Invoke<T>(IFileSystemCommand command, FileSystemConnection connection, CancellationToken cancellationToken);
}

/// <summary>A handler for one native command type.</summary>
/// <typeparam name="TCommand">The command this handler carries out.</typeparam>
[ExcludeFromCodeCoverage]
public abstract class FileSystemNativeCommandHandlerBase<TCommand> : FileSystemNativeCommandHandlerBase
    where TCommand : class, IFileSystemCommand
{
    /// <summary>Initializes the handler with the identity the collection indexes it by.</summary>
    /// <param name="name">The command type name, as the command names itself.</param>
    protected FileSystemNativeCommandHandlerBase(string name)
        : base(name)
    {
    }

    /// <inheritdoc/>
    public sealed override Task<IGenericResult<T>> Invoke<T>(IFileSystemCommand command, FileSystemConnection connection, CancellationToken cancellationToken) =>
        command is TCommand typed
            ? Handle<T>(typed, connection, cancellationToken)
            : Task.FromResult(connection.RefuseNative<T>($"native command '{command.CommandType}' is not the type its handler carries out"));

    /// <summary>Carries out the command.</summary>
    /// <typeparam name="T">What the caller asks for.</typeparam>
    /// <param name="command">The command.</param>
    /// <param name="connection">The connection that keeps the files.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The command's result.</returns>
    protected abstract Task<IGenericResult<T>> Handle<T>(TCommand command, FileSystemConnection connection, CancellationToken cancellationToken);
}
