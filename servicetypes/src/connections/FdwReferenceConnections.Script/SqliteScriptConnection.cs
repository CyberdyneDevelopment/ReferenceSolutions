using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Commands.Data.Abstractions;
using Fdw.Data.RowSources.Abstractions;
using Fdw.Messages;
using Fdw.Data.Sqlite.ErrorHandlers;
using Fdw.Data.Sqlite.Logging;
using Fdw.Results;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.Scripts;
using FdwReferenceConnections.Sqlite;
using Microsoft.Data.Sqlite;

namespace FdwReferenceConnections.Script;

/// <summary>
/// SQLite takes a script (FDW-1447): this wraps a <see cref="FdwReferenceConnections.Sqlite.SqliteConnection"/> and runs text a data engineer
/// wrote with named parameters, as a query that answers its rows or as a command that answers the rows it affected. Values are
/// driver parameters, never part of the text.
/// </summary>
public sealed class SqliteScriptConnection : IScriptedDataConnection, ILimitsScripts
{
    private readonly FdwReferenceConnections.Sqlite.SqliteConnection _connection;

    /// <summary>Initializes a new instance of the <see cref="SqliteScriptConnection"/> class.</summary>
    /// <param name="connection">The SQLite connection the script runs on.</param>
    public SqliteScriptConnection(FdwReferenceConnections.Sqlite.SqliteConnection connection)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
    }

    /// <inheritdoc/>
    /// <remarks>Every script runs under a <see cref="SqliteAttachLimit"/>.</remarks>
    public IGenericResult ScriptsAreLimited() => GenericResult.Success();

    /// <inheritdoc/>
    public Task<IGenericResult<T>> Execute<T>(IScriptedDataCommand<T> command, CancellationToken cancellationToken = default)
        => ScriptedCommands.Route(
            command,
            read => ReadScript(read, cancellationToken),
            run => RunScript(run, cancellationToken),
            stream => StreamScript(stream, cancellationToken),
            _connection.ScriptLogger);

    private static SqliteCommand ScriptStatement(IScriptedDataCommand command)
    {
        var statement = new SqliteCommand(command.Text);
        ScriptedRows.Bind(statement, command.Parameters, "@");
        return statement;
    }

    private async Task<IGenericResult<IReadOnlyList<IDictionary<string, object?>>>> ReadScript(
        IScriptReadCommand command, CancellationToken cancellationToken)
    {
        var logger = _connection.ScriptLogger;
        var name = _connection.ScriptConnectionName;
        try
        {
            var adoConnection = _connection.CreateAdoConnection();
            await using (adoConnection.ConfigureAwait(false))
            {
                await adoConnection.OpenAsync(cancellationToken).ConfigureAwait(false);
                using var limit = new SqliteAttachLimit(adoConnection);
                using var statement = ScriptStatement(command);
                statement.Connection = adoConnection;
                SqliteConnectionLog.ExecutingCommand(logger, name, command.Text, statement.Parameters.Count);

                using var reader = await statement.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                return await ScriptedRows.Read(reader, command.Take, logger, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (SqliteException ex)
        {
            return GenericResult<IReadOnlyList<IDictionary<string, object?>>>.Failure(
                ExceptionResultExtensions.FlattenException(ex).Prepend(SqliteErrorHandlers.FailureMessage(logger, ex, name)));
        }
        catch (Exception ex)
        {
            return GenericResult<IReadOnlyList<IDictionary<string, object?>>>.Failure(
                SqliteConnectionLog.ExecutionFailedWithException(logger, ex, name));
        }
    }

    // Streams the rows (FDW-4903): opened as a read is, on its own connection whose command timeout is the configured one (the
    // connection string's Default Timeout); then the connection, the statement and the reader belong to the record source, which
    // releases them when the read ends.
    private async Task<IGenericResult<IRecordSource<DataRecord>>> StreamScript(IScriptStreamCommand command, CancellationToken cancellationToken)
    {
        var logger = _connection.ScriptLogger;
        var name = _connection.ScriptConnectionName;
        var statement = ScriptStatement(command);
        Microsoft.Data.Sqlite.SqliteConnection? adoConnection = null;
        SqliteAttachLimit? limit = null;
        SqliteDataReader? reader = null;
        try
        {
            adoConnection = _connection.CreateAdoConnection();
            await adoConnection.OpenAsync(cancellationToken).ConfigureAwait(false);
            limit = new SqliteAttachLimit(adoConnection);
            statement.Connection = adoConnection;
            SqliteConnectionLog.ExecutingCommand(logger, name, command.Text, statement.Parameters.Count);

            reader = await statement.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            return ScriptedRows.Open(reader, [reader, statement, limit, adoConnection], command.Take, ex => ReadFailed(ex, name), logger);
        }
        catch (Exception ex)
        {
            await Release(reader, statement, limit, adoConnection).ConfigureAwait(false);
            return GenericResult<IRecordSource<DataRecord>>.Failure(ReadFailed(ex, name));
        }
    }

    // What a failure of the database is, opening the stream or reading it: the same messages a failed read has.
    private IEnumerable<IGenericMessage> ReadFailed(Exception exception, string name)
    {
        var logger = _connection.ScriptLogger;
        return exception is SqliteException sqlite
            ? ExceptionResultExtensions.FlattenException(sqlite).Prepend(SqliteErrorHandlers.FailureMessage(logger, sqlite, name))
            : [SqliteConnectionLog.ExecutionFailedWithException(logger, exception, name)];
    }

    // Releases what a stream that did not open holds: the reader, the statement, the limit, then the connection.
    private static async Task Release(
        SqliteDataReader? reader, SqliteCommand statement, SqliteAttachLimit? limit, Microsoft.Data.Sqlite.SqliteConnection? adoConnection)
    {
        if (reader is not null)
        {
            await reader.DisposeAsync().ConfigureAwait(false);
        }

        await statement.DisposeAsync().ConfigureAwait(false);
        limit?.Dispose();
        if (adoConnection is not null)
        {
            await adoConnection.DisposeAsync().ConfigureAwait(false);
        }
    }

    private async Task<IGenericResult<int>> RunScript(IScriptRunCommand command, CancellationToken cancellationToken)
    {
        var logger = _connection.ScriptLogger;
        var name = _connection.ScriptConnectionName;
        try
        {
            var adoConnection = _connection.CreateAdoConnection();
            await using (adoConnection.ConfigureAwait(false))
            {
                await adoConnection.OpenAsync(cancellationToken).ConfigureAwait(false);
                using var limit = new SqliteAttachLimit(adoConnection);
                using var statement = ScriptStatement(command);
                statement.Connection = adoConnection;
                SqliteConnectionLog.ExecutingCommand(logger, name, command.Text, statement.Parameters.Count);

                var affected = await statement.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                SqliteConnectionLog.CommandCompleted(logger, name, affected);
                return GenericResult<int>.Success(affected);
            }
        }
        catch (SqliteException ex)
        {
            return GenericResult<int>.Failure(
                ExceptionResultExtensions.FlattenException(ex).Prepend(SqliteErrorHandlers.FailureMessage(logger, ex, name)));
        }
        catch (Exception ex)
        {
            return GenericResult<int>.Failure(SqliteConnectionLog.ExecutionFailedWithException(logger, ex, name));
        }
    }
}
