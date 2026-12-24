using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections;
using Fdw.Results;
using FdwReferenceData.FileSystem;

namespace FdwReferenceConnections.FileSystem.Handlers;

/// <summary>
/// Carries out one kind of native FileSystem command (the read, write, find, update and delete the translator builds) on the connection:
/// the collection <see cref="FileSystemNativeCommandHandlers"/> holds one for each, named as the command names itself.
/// </summary>
public interface IFileSystemNativeCommandHandler : ITypeOption<int, IFileSystemNativeCommandHandler>
{
    /// <summary>Carries out the command and answers its result as <typeparamref name="T"/>.</summary>
    /// <typeparam name="T">What the caller asks for.</typeparam>
    /// <param name="command">The command; it is the type this handler carries out, or the answer is a coded refusal.</param>
    /// <param name="connection">The connection that keeps the files.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The command's result.</returns>
    Task<IGenericResult<T>> Invoke<T>(IFileSystemCommand command, FileSystemConnection connection, CancellationToken cancellationToken);
}
