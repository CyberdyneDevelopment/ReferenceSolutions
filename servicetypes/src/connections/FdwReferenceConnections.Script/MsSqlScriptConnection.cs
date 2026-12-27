using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Commands.Data.Abstractions;
using Fdw.Data.RowSources.Abstractions;
using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.Maintenance;
using Fdw.Services.Connections.MsSql.Logging;
using Fdw.Services.Connections.Scripts;
using FdwReferenceConnections.MsSql;
using FdwReferenceConnections.MsSql.Logging;
using Microsoft.Data.SqlClient;

namespace FdwReferenceConnections.Script;

/// <summary>
/// SQL Server takes a script (FDW-1447): this wraps a <see cref="MsSqlConnection"/> and runs text a data engineer wrote with
/// named parameters, as a query that answers its rows or as a command that answers the rows it affected.
/// </summary>
/// <remarks>
/// A script runs as every read and write does: on one of the connection's pooled connections, with the caller's session
/// context placed first, so row-level security holds for it. Its values are SQL parameters and never part of the text. It runs
/// in the database the connection is configured with and is one batch (no <c>GO</c>). A maintenance command (FDW-10372) runs the
/// same way, one statement at a time.
/// </remarks>
public sealed class MsSqlScriptConnection : IScriptedDataConnection, IMaintainedDataConnection, ILimitsScripts
{
    private readonly MsSqlConnection _connection;

    /// <summary>Initializes a new instance of the <see cref="MsSqlScriptConnection"/> class.</summary>
    /// <param name="connection">The SQL Server connection the script runs on.</param>
    public MsSqlScriptConnection(MsSqlConnection connection)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
    }

    /// <inheritdoc/>
    public IGenericResult ScriptsAreLimited()
        => _connection.KeepsSessions
            ? GenericResult.Success()
            : GenericResult.Failure(MsSqlSessionLogger.ScriptsNotLimited(_connection.ScriptLogger, _connection.ScriptConnectionName));

    /// <inheritdoc/>
    public Task<IGenericResult<T>> Execute<T>(IScriptedDataCommand<T> command, CancellationToken cancellationToken = default)
        => ScriptedCommands.Route(
            command,
            read => ReadScript(read, cancellationToken),
            run => RunScript(run, cancellationToken),
            stream => StreamScript(stream, cancellationToken),
            _connection.ScriptLogger);

    /// <inheritdoc/>
    public Task<IGenericResult<MaintenanceOutcome>> Execute(IMaintenanceCommand command, CancellationToken cancellationToken = default)
        => MaintenanceRunner.Run(
            command,
            MsSqlMaintenanceTranslators.All(),
            _connection.ScriptConnectionName,
            async (query, token) =>
            {
                using var statement = Statement(query, command.Timeout);
                return await ReadRows(statement, null, token).ConfigureAwait(false);
            },
            async (run, token) =>
            {
                using var statement = Statement(run, command.Timeout);
                return await RunStatement(statement, token).ConfigureAwait(false);
            },
            _connection.ScriptLogger,
            cancellationToken);

    // A statement of a maintenance command, with the command's own timeout when it has one.
    private SqlCommand Statement(MaintenanceStatement maintenance, MaintenanceTimeout? timeout)
    {
        var statement = new SqlCommand(maintenance.Text);
        ScriptedRows.Bind(statement, maintenance.Parameters, "@");
        if (timeout is not null)
            _connection.Limit(statement, timeout.Length, timeout.Owner);

        return statement;
    }

    // The statement a script is: its text with its values as parameters. Internal so the tests can check what is sent.
    internal static SqlCommand ScriptStatement(IScriptedDataCommand command)
    {
        var statement = new SqlCommand(command.Text);
        ScriptedRows.Bind(statement, command.Parameters, "@");
        return statement;
    }

    private async Task<IGenericResult<IReadOnlyList<IDictionary<string, object?>>>> ReadScript(IScriptReadCommand command, CancellationToken cancellationToken)
    {
        using var statement = ScriptStatement(command);
        return await ReadRows(statement, command.Take, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IGenericResult<IReadOnlyList<IDictionary<string, object?>>>> ReadRows(SqlCommand statement, int? take, CancellationToken cancellationToken)
    {
        var text = statement.CommandText;
        var logger = _connection.ScriptLogger;
        var placement = MsSqlConnection.SessionContextPlacement.Separate;

        try
        {
            var opened = await _connection.OpenSession(cancellationToken).ConfigureAwait(false);
            if (opened.IsFailure || opened.Value is not { } session)
                return opened.ToNewResult<IReadOnlyList<IDictionary<string, object?>>>();

            await using (session.ConfigureAwait(false))
            {
                var sqlConnection = session.Connection;
                _connection.Attach(statement, sqlConnection);

                var placed = await _connection.PlaceSessionContext(sqlConnection, statement, cancellationToken).ConfigureAwait(false);
                if (!placed.IsSuccess || placed.Value is not { } placedContext)
                    return placed.ToNewResult<IReadOnlyList<IDictionary<string, object?>>>();

                placement = placedContext;
                MsSqlConnectionLogger.ExecutingSqlCommand(logger, text, statement.Parameters.Count);

                using var reader = await statement.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                placement.Applied(sqlConnection);
                return await ScriptedRows.Read(reader, take, logger, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (SqlException ex)
        {
            MsSqlConnectionLogger.SqlExecutionError(logger, text, ex.Message, ex.Number);
            return GenericResult<IReadOnlyList<IDictionary<string, object?>>>.Failure(_connection.FailureMessages(statement, placement, ex, text));
        }
        catch (Exception ex)
        {
            MsSqlConnectionLogger.ExecutionException(logger, text, ex.Message);
            return GenericResult<IReadOnlyList<IDictionary<string, object?>>>.Failure(MsSqlConnectionLogger.SqlExecutionFailedWithMessage(logger, ex, text));
        }
    }

    // Streams the rows (FDW-4903): opened as a read is, on a pooled connection with the configured command timeout and the
    // caller's session context, then the connection, the statement and the reader belong to the record source, which releases
    // them when the rows are read, the read fails or the caller stops.
    private async Task<IGenericResult<IRecordSource<DataRecord>>> StreamScript(IScriptStreamCommand command, CancellationToken cancellationToken)
    {
        var statement = ScriptStatement(command);
        var text = command.Text;
        var logger = _connection.ScriptLogger;
        var placement = MsSqlConnection.SessionContextPlacement.Separate;
        MsSqlSession? session = null;
        SqlDataReader? reader = null;
        try
        {
            var opened = await _connection.OpenSession(cancellationToken).ConfigureAwait(false);
            if (opened.IsFailure || opened.Value is null)
            {
                await Release(null, statement, null).ConfigureAwait(false);
                return opened.ToNewResult<IRecordSource<DataRecord>>();
            }

            session = opened.Value;
            var sqlConnection = session.Connection;
            _connection.Attach(statement, sqlConnection);

            var placed = await _connection.PlaceSessionContext(sqlConnection, statement, cancellationToken).ConfigureAwait(false);
            if (!placed.IsSuccess || placed.Value is not { } placedContext)
            {
                await Release(null, statement, session).ConfigureAwait(false);
                return placed.ToNewResult<IRecordSource<DataRecord>>();
            }

            placement = placedContext;
            MsSqlConnectionLogger.ExecutingSqlCommand(logger, text, statement.Parameters.Count);

            reader = await statement.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            placement.Applied(sqlConnection);
            return ScriptedRows.Open(reader, [reader, statement, session], command.Take, ex => ReadFailed(statement, placedContext, ex, text), logger);
        }
        catch (SqlException ex)
        {
            await Release(reader, statement, session).ConfigureAwait(false);
            MsSqlConnectionLogger.SqlExecutionError(logger, text, ex.Message, ex.Number);
            return GenericResult<IRecordSource<DataRecord>>.Failure(_connection.FailureMessages(statement, placement, ex, text));
        }
        catch (Exception ex)
        {
            await Release(reader, statement, session).ConfigureAwait(false);
            MsSqlConnectionLogger.ExecutionException(logger, text, ex.Message);
            return GenericResult<IRecordSource<DataRecord>>.Failure(MsSqlConnectionLogger.SqlExecutionFailedWithMessage(logger, ex, text));
        }
    }

    // What a failure of the server while the rows are read is: the same messages a failed read has, timeout included.
    private IEnumerable<IGenericMessage> ReadFailed(SqlCommand statement, MsSqlConnection.SessionContextPlacement placement, Exception exception, string text)
    {
        var logger = _connection.ScriptLogger;
        if (exception is SqlException sql)
        {
            MsSqlConnectionLogger.SqlExecutionError(logger, text, sql.Message, sql.Number);
            return _connection.FailureMessages(statement, placement, sql, text);
        }

        MsSqlConnectionLogger.ExecutionException(logger, text, exception.Message);
        return [MsSqlConnectionLogger.SqlExecutionFailedWithMessage(logger, exception, text)];
    }

    // Releases what a stream that did not open holds: the reader, the statement, then the session.
    private static async Task Release(SqlDataReader? reader, SqlCommand statement, MsSqlSession? session)
    {
        if (reader is not null)
        {
            await reader.DisposeAsync().ConfigureAwait(false);
        }

        await statement.DisposeAsync().ConfigureAwait(false);
        if (session is not null)
        {
            await session.DisposeAsync().ConfigureAwait(false);
        }
    }

    private async Task<IGenericResult<int>> RunScript(IScriptRunCommand command, CancellationToken cancellationToken)
    {
        using var statement = ScriptStatement(command);
        return await RunStatement(statement, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IGenericResult<int>> RunStatement(SqlCommand statement, CancellationToken cancellationToken)
    {
        var text = statement.CommandText;
        var logger = _connection.ScriptLogger;
        var placement = MsSqlConnection.SessionContextPlacement.Separate;

        try
        {
            var opened = await _connection.OpenSession(cancellationToken).ConfigureAwait(false);
            if (opened.IsFailure || opened.Value is not { } session)
                return opened.ToNewResult<int>();

            await using (session.ConfigureAwait(false))
            {
                var sqlConnection = session.Connection;
                _connection.Attach(statement, sqlConnection);

                var placed = await _connection.PlaceSessionContext(sqlConnection, statement, cancellationToken).ConfigureAwait(false);
                if (!placed.IsSuccess || placed.Value is not { } placedContext)
                    return placed.ToNewResult<int>();

                placement = placedContext;
                MsSqlConnectionLogger.ExecutingSqlCommand(logger, text, statement.Parameters.Count);

                var affected = await statement.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                placement.Applied(sqlConnection);
                MsSqlConnectionLogger.SqlCommandExecuted(logger, text, affected);
                return GenericResult<int>.Success(affected);
            }
        }
        catch (SqlException ex)
        {
            MsSqlConnectionLogger.SqlExecutionError(logger, text, ex.Message, ex.Number);
            return GenericResult<int>.Failure(_connection.FailureMessages(statement, placement, ex, text));
        }
        catch (Exception ex)
        {
            MsSqlConnectionLogger.ExecutionException(logger, text, ex.Message);
            return GenericResult<int>.Failure(MsSqlConnectionLogger.SqlExecutionFailedWithMessage(logger, ex, text));
        }
    }
}
