using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Abstractions;
using Fdw.Collections;
using Fdw.Results;

namespace FdwReferenceConnections.FileSystem.Handlers;

/// <summary>
/// The type the document handler collection is built on: one concrete base every handler shares, carrying the Id and Name the collection
/// indexes by (the command type it carries out). Handlers are generic over their command, so that form cannot be the collection's base.
/// </summary>
[ExcludeFromCodeCoverage]
public abstract class FileSystemDocumentHandlerBase : TypeOptionBase<FileSystemDocumentHandlerBase>, IFileSystemDocumentHandler
{
    /// <summary>Initializes the handler with the identity the collection indexes it by.</summary>
    /// <param name="name">The command type name, as the command names itself (for example <c>Upload</c>).</param>
    protected FileSystemDocumentHandlerBase(string name)
        : base(name)
    {
    }

    /// <inheritdoc/>
    public abstract Task<object> Invoke(IGenericCommand command, FileSystemConnection connection, CancellationToken cancellationToken);
}

/// <summary>A handler for one document command type, whose result is <typeparamref name="TResult"/>.</summary>
/// <typeparam name="TCommand">The command this handler carries out.</typeparam>
/// <typeparam name="TResult">What the command answers.</typeparam>
[ExcludeFromCodeCoverage]
public abstract class FileSystemDocumentHandlerBase<TCommand, TResult> : FileSystemDocumentHandlerBase
    where TCommand : class, IGenericCommand
{
    /// <summary>Initializes the handler with the identity the collection indexes it by.</summary>
    /// <param name="name">The command type name, as the command names itself.</param>
    protected FileSystemDocumentHandlerBase(string name)
        : base(name)
    {
    }

    /// <inheritdoc/>
    public sealed override async Task<object> Invoke(IGenericCommand command, FileSystemConnection connection, CancellationToken cancellationToken)
    {
        if (command is not TCommand typed)
            return FileSystemDocumentStore.NotAnswered<TResult>($"the command '{command.CommandType}' is not the type its handler carries out", connection.Documents.Log);

        return await Handle(typed, connection, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Carries out the command.</summary>
    /// <param name="command">The command, already checked by <c>FirstProblem</c>.</param>
    /// <param name="connection">The connection whose documents the command is carried out on.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The command's result.</returns>
    protected abstract Task<IGenericResult<TResult>> Handle(TCommand command, FileSystemConnection connection, CancellationToken cancellationToken);
}
