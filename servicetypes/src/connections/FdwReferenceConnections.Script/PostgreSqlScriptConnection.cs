using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Commands.Data.Abstractions;
using Fdw.Data.RowSources.Abstractions;
using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.Maintenance;
using Fdw.Services.Connections.PostgreSql.Logging;
using Fdw.Services.Connections.Scripts;
using FdwReferenceConnections.PostgreSql;
using FdwReferenceConnections.PostgreSql.Logging;
using Npgsql;

namespace FdwReferenceConnections.Script;

/// <summary>
/// PostgreSQL takes a script (FDW-1447): this wraps a <see cref="PostgreSqlConnection"/> and runs text a data engineer wrote with
/// named parameters, as a query that answers its rows or as a command that answers the rows it affected. Values are driver
/// parameters, never part of the text, and the script is one command on the connection's database. A maintenance command
/// (FDW-10372) runs one statement at a time.
/// </summary>
public sealed class PostgreSqlScriptConnection : IScriptedDataConnection, IMaintainedDataConnection, ILimitsScripts
{
    // Whether the login has, or can take, a right that reaches outside its database. By session_user, which a script cannot change without being a superuser.
    private const string ServerRightsText = """
        SELECT EXISTS (
            SELECT 1 FROM pg_catalog.pg_roles
            WHERE (rolsuper OR rolname IN ('pg_execute_server_program', 'pg_read_server_files', 'pg_write_server_files'))
              AND pg_catalog.pg_has_role(session_user, oid, 'MEMBER'))
        """;

    private readonly PostgreSqlConnection _connection;

    /// <summary>Initializes a new instance of the <see cref="PostgreSqlScriptConnection"/> class.</summary>
    /// <param name="connection">The PostgreSQL connection the script runs on.</param>
    public PostgreSqlScriptConnection(PostgreSqlConnection connection)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
    }

    /// <inheritdoc/>
    /// <remarks>A PostgreSQL session reaches its own database alone, unless its login has rights on the server; each script checks that before it runs.</remarks>
    public IGenericResult ScriptsAreLimited() => GenericResult.Success();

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
            PostgreSqlMaintenanceTranslators.All(),
            _connection.ScriptConnectionName,
            (query, token) => Maintain(
                query,
                command.Timeout,
                async (statement, stop) =>
                {
                    using var reader = await statement.ExecuteReaderAsync(stop).ConfigureAwait(false);
                    return await ScriptedRows.Read(reader, null, _connection.ScriptLogger, stop).ConfigureAwait(false);
                },
                token),
            (run, token) => Maintain(
                run,
                command.Timeout,
                async (statement, stop) => GenericResult<int>.Success(await statement.ExecuteNonQueryAsync(stop).ConfigureAwait(false)),
                token),
            _connection.ScriptLogger,
            cancellationToken);

    // Runs one statement of a maintenance command on a clone of the connection. Why a clone, as a stream has: an index rebuild can run for hours and
    // would hold the shared connection from every other command, and it is refused inside a transaction the shared connection may be in.
    private async Task<IGenericResult<T>> Maintain<T>(
        MaintenanceStatement maintenance,
        MaintenanceTimeout? timeout,
        Func<NpgsqlCommand, CancellationToken, Task<IGenericResult<T>>> execute,
        CancellationToken cancellationToken)
    {
        var logger = _connection.ScriptLogger;
        try
        {
            var own = Clone();
            await using (own.ConfigureAwait(false))
            {
                await own.OpenAsync(cancellationToken).ConfigureAwait(false);
                PostgreSqlConnectionLog.ConnectionOpened(logger, _connection.ScriptConnectionName);

                using var statement = new NpgsqlCommand(maintenance.Text, own);
                ScriptedRows.Bind(statement, maintenance.Parameters, "@");
                if (timeout is not null)
                    PostgreSqlConnection.Limit(statement, timeout.Length);

                PostgreSqlConnectionLog.ExecutingSqlCommand(logger, maintenance.Text, statement.Parameters.Count);
                return await execute(statement, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (NpgsqlException ex) when (timeout is not null && PostgreSqlConnection.OutranCommandTimeout(ex))
        {
            return GenericResult<T>.Failure(
                ExceptionResultExtensions.FlattenException(ex)
                    .Prepend(PostgreSqlConnectionLog.QueryFailed(logger, ex, _connection.ScriptConnectionName))
                    .Prepend(_connection.CommandTimedOut(maintenance.Text, timeout.Length, timeout.Owner)));
        }
        catch (NpgsqlException ex)
        {
            return GenericResult<T>.Failure(Failed(ex, maintenance.Text));
        }
        catch (Exception ex)
        {
            return GenericResult<T>.Failure(PostgreSqlConnectionLog.SqlExecutionFailed(logger, ex, maintenance.Text));
        }
    }

    private static NpgsqlCommand ScriptStatement(IScriptedDataCommand command)
    {
        var statement = new NpgsqlCommand(command.Text);
        ScriptedRows.Bind(statement, command.Parameters, "@");
        return statement;
    }

    private async Task<IGenericResult<IReadOnlyList<IDictionary<string, object?>>>> ReadScript(
        IScriptReadCommand command, CancellationToken cancellationToken)
    {
        var logger = _connection.ScriptLogger;
        try
        {
            using var statement = ScriptStatement(command);
            await using var own = Clone();
            var opened = await OpenForScript(own, statement, command.Text, cancellationToken).ConfigureAwait(false);
            if (opened.IsFailure)
                return opened.ToNewResult<IReadOnlyList<IDictionary<string, object?>>>();

            using var reader = await statement.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            return await ScriptedRows.Read(reader, command.Take, logger, cancellationToken).ConfigureAwait(false);
        }
        catch (NpgsqlException ex)
        {
            return GenericResult<IReadOnlyList<IDictionary<string, object?>>>.Failure(Failed(ex, command.Text));
        }
        catch (Exception ex)
        {
            return GenericResult<IReadOnlyList<IDictionary<string, object?>>>.Failure(
                PostgreSqlConnectionLog.SqlExecutionFailed(logger, ex, command.Text));
        }
    }

    // Streams the rows (FDW-4903) on a clone of the connection: CloneWith keeps its password, SSL settings and command timeout,
    // all of which are in its connection string. Why a clone and not the shared connection: the reader stays open
    // while the rows are read, and an open reader would hold the shared connection from every other command until it ended. The
    // clone, the statement and the reader belong to the record source, which releases them when the read ends.
    private async Task<IGenericResult<IRecordSource<DataRecord>>> StreamScript(IScriptStreamCommand command, CancellationToken cancellationToken)
    {
        var logger = _connection.ScriptLogger;
        var statement = ScriptStatement(command);
        NpgsqlConnection? streamConnection = null;
        NpgsqlDataReader? reader = null;
        try
        {
            streamConnection = Clone();
            var opened = await OpenForScript(streamConnection, statement, command.Text, cancellationToken).ConfigureAwait(false);
            if (opened.IsFailure)
            {
                await Release(null, statement, streamConnection).ConfigureAwait(false);
                return opened.ToNewResult<IRecordSource<DataRecord>>();
            }

            reader = await statement.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            return ScriptedRows.Open(reader, [reader, statement, streamConnection], command.Take, ex => ReadFailed(ex, command.Text), logger);
        }
        catch (NpgsqlException ex)
        {
            await Release(reader, statement, streamConnection).ConfigureAwait(false);
            return GenericResult<IRecordSource<DataRecord>>.Failure(Failed(ex, command.Text));
        }
        catch (Exception ex)
        {
            await Release(reader, statement, streamConnection).ConfigureAwait(false);
            return GenericResult<IRecordSource<DataRecord>>.Failure(PostgreSqlConnectionLog.SqlExecutionFailed(logger, ex, command.Text));
        }
    }

    // What a failure of the server while the rows are read is: the same messages a failed read has, timeout included.
    private IEnumerable<IGenericMessage> ReadFailed(Exception exception, string text) =>
        exception is NpgsqlException npgsql
            ? Failed(npgsql, text)
            : [PostgreSqlConnectionLog.SqlExecutionFailed(_connection.ScriptLogger, exception, text)];

    // Releases what a stream that did not open holds: the reader, the statement, then the clone.
    private static async Task Release(NpgsqlDataReader? reader, NpgsqlCommand statement, NpgsqlConnection? streamConnection)
    {
        if (reader is not null)
        {
            await reader.DisposeAsync().ConfigureAwait(false);
        }

        await statement.DisposeAsync().ConfigureAwait(false);
        if (streamConnection is not null)
        {
            await streamConnection.DisposeAsync().ConfigureAwait(false);
        }
    }

    private async Task<IGenericResult<int>> RunScript(IScriptRunCommand command, CancellationToken cancellationToken)
    {
        var logger = _connection.ScriptLogger;
        try
        {
            using var statement = ScriptStatement(command);
            await using var own = Clone();
            var opened = await OpenForScript(own, statement, command.Text, cancellationToken).ConfigureAwait(false);
            if (opened.IsFailure)
                return opened.ToNewResult<int>();

            var affected = await statement.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            PostgreSqlConnectionLog.SqlCommandExecuted(logger, command.Text, affected);
            return GenericResult<int>.Success(affected);
        }
        catch (NpgsqlException ex)
        {
            return GenericResult<int>.Failure(Failed(ex, command.Text));
        }
        catch (Exception ex)
        {
            return GenericResult<int>.Failure(PostgreSqlConnectionLog.SqlExecutionFailed(logger, ex, command.Text));
        }
    }

    // What a failed script says: the connection's failure and the exception chain, and, when the script outran the connection's
    // command timeout, first the coded message that names the connection and the seconds.
    private IEnumerable<IGenericMessage> Failed(NpgsqlException exception, string text)
    {
        var messages = ExceptionResultExtensions.FlattenException(exception)
            .Prepend(_connection.CommandFailed(exception, text));
        return PostgreSqlConnection.OutranCommandTimeout(exception) ? messages.Prepend(_connection.CommandTimedOut(text)) : messages;
    }

    // A connection of the script's own, with the password, SSL settings and command timeout of the shared one. What a script leaves on a session (a role it
    // took, a setting it changed) never meets the shared connection's commands.
    private NpgsqlConnection Clone()
    {
        var inner = _connection.InnerConnection;
        return inner.CloneWith(inner.ConnectionString);
    }

    // Opens the script's connection, and refuses the script when its login has rights outside the connection's database.
    private async Task<IGenericResult> OpenForScript(NpgsqlConnection own, NpgsqlCommand statement, string text, CancellationToken cancellationToken)
    {
        var logger = _connection.ScriptLogger;
        await own.OpenAsync(cancellationToken).ConfigureAwait(false);
        PostgreSqlConnectionLog.ConnectionOpened(logger, _connection.ScriptConnectionName);

        using (var rights = new NpgsqlCommand(ServerRightsText, own))
        {
            if (await rights.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) is not false)
                return GenericResult.Failure(PostgreSqlScriptLimitLogger.ServerRightsRefused(logger, _connection.ScriptConnectionName));
        }

        statement.Connection = own;
        PostgreSqlConnectionLog.ExecutingSqlCommand(logger, text, statement.Parameters.Count);
        return GenericResult.Success();
    }
}
