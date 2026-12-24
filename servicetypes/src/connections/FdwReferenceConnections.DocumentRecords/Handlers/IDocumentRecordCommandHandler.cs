using System.Threading;
using System.Threading.Tasks;
using Fdw.Abstractions;
using Fdw.Collections;
using Fdw.Results;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>
/// Carries out one kind of document record command (FDW-3673) on the SQL Server connection that keeps the records: the collection
/// <see cref="DocumentRecordCommandHandlers"/> holds one for each command type, named as the command names itself.
/// </summary>
public interface IDocumentRecordCommandHandler : ITypeOption<int, IDocumentRecordCommandHandler>
{
    /// <summary>Carries out the command and answers its result, whatever result type that command asks for.</summary>
    /// <param name="command">The command; it is the type this handler carries out, or the answer is a coded refusal.</param>
    /// <param name="connection">The connection that keeps the records.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The command's <c>IGenericResult&lt;T&gt;</c>, boxed.</returns>
    Task<object> Invoke(IGenericCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken);
}
