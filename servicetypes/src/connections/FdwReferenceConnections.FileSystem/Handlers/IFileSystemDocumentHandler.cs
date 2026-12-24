using System.Threading;
using System.Threading.Tasks;
using Fdw.Abstractions;
using Fdw.Collections;

namespace FdwReferenceConnections.FileSystem.Handlers;

/// <summary>
/// Carries out one kind of document command (FDW-1798) over the folder the FileSystem connection keeps its documents in: the collection
/// <see cref="FileSystemDocumentHandlers"/> holds one for each command type, named as the command names itself.
/// </summary>
public interface IFileSystemDocumentHandler : ITypeOption<int, IFileSystemDocumentHandler>
{
    /// <summary>Carries out the command and answers its result, whatever result type that command asks for.</summary>
    /// <param name="command">The command; it is the type this handler carries out, or the answer is a coded refusal.</param>
    /// <param name="connection">The connection whose documents the command is carried out on.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The command's <c>IGenericResult&lt;T&gt;</c>, boxed.</returns>
    Task<object> Invoke(IGenericCommand command, FileSystemConnection connection, CancellationToken cancellationToken);
}
