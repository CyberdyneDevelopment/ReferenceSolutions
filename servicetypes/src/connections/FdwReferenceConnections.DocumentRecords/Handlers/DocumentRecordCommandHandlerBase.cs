using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Abstractions;
using Fdw.Collections;
using Fdw.Results;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>
/// The type the handler collection is built on: one concrete base every handler shares, carrying the Id and Name the collection indexes by
/// (the command type it carries out). Handlers are generic over their command, so that form cannot be the collection's base.
/// </summary>
[ExcludeFromCodeCoverage]
public abstract class DocumentRecordCommandHandlerBase : TypeOptionBase<DocumentRecordCommandHandlerBase>, IDocumentRecordCommandHandler
{
    /// <summary>Initializes the handler with the identity the collection indexes it by.</summary>
    /// <param name="name">The command type name, as the command names itself (for example <c>GetDocumentRecord</c>).</param>
    protected DocumentRecordCommandHandlerBase(string name)
        : base(name)
    {
    }

    /// <inheritdoc/>
    public abstract Task<object> Invoke(IGenericCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken);
}

/// <summary>A handler for one command type, whose result is <typeparamref name="TResult"/>.</summary>
/// <typeparam name="TCommand">The command this handler carries out.</typeparam>
/// <typeparam name="TResult">What the command answers.</typeparam>
[ExcludeFromCodeCoverage]
public abstract class DocumentRecordCommandHandlerBase<TCommand, TResult> : DocumentRecordCommandHandlerBase
    where TCommand : class, IGenericCommand
{
    /// <summary>Initializes the handler with the identity the collection indexes it by.</summary>
    /// <param name="name">The command type name, as the command names itself.</param>
    protected DocumentRecordCommandHandlerBase(string name)
        : base(name)
    {
    }

    /// <inheritdoc/>
    public sealed override async Task<object> Invoke(IGenericCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken)
    {
        if (command is not TCommand typed)
            return connection.NotAnswered<TResult>(command.CommandType, "the command is not the type its handler carries out");

        return await Handle(typed, connection, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Carries out the command.</summary>
    /// <param name="command">The command, already checked by <c>FirstProblem</c>.</param>
    /// <param name="connection">The connection that keeps the records.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The command's result.</returns>
    protected abstract Task<IGenericResult<TResult>> Handle(TCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken);
}
