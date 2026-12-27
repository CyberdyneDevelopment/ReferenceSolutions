using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Commands.Data.Abstractions;
using Fdw.Data.Abstractions;
using Fdw.Results;
using Fdw.Services.Connections;
using Fdw.Services.Connections.Abstractions;
using Fdw.Data.Sqlite.ErrorHandlers;
using Fdw.Data.Sqlite.Logging;
using Fdw.Services.Connections.Sql;
using Fdw.Data.Sqlite.Results;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using SqliteAdoConnection = Microsoft.Data.Sqlite.SqliteConnection;
using Fdw.Services.Connections.Sqlite;

namespace FdwReferenceConnections.Sqlite;

/// <summary>
/// Holds an open <see cref="SqliteAdoConnection"/> and a live <see cref="SqliteTransaction"/>.
/// All Execute calls run inside that transaction. Commit or Rollback to end the scope.
/// </summary>
internal sealed class SqliteDataConnectionTransaction : IDataConnectionTransaction
{
    private readonly SqliteAdoConnection _connection;
    private readonly SqliteTransaction _transaction;
    private readonly ILogger _logger;
    private readonly string _connectionName;
    private bool _disposed;

    /// <summary>Gets the setting the connection tells its translators, or null when it states none (FDW-4267); the unit of work translates through the same setting.</summary>
    internal required TranslationSettings TranslationSettings { get; init; }

    internal SqliteDataConnectionTransaction(
        SqliteAdoConnection connection,
        SqliteTransaction transaction,
        ILogger logger,
        string connectionName)
    {
        _connection = connection;
        _transaction = transaction;
        _logger = logger;
        _connectionName = connectionName;
    }

    /// <inheritdoc/>
    public bool IsActive => !_disposed && _transaction != null;

    /// <inheritdoc/>
    public async Task<IGenericResult<T>> Execute<T>(
        IDataCommand command,
        IDataContainer container,
        CancellationToken cancellationToken = default)
    {
        SqliteConnectionLog.TraceTransactionExecuteEntry(_logger, _connectionName);

        if (_disposed)
            return GenericResult<T>.Failure(
                SqliteDataResultCodes.ByName("TransactionDisposed"),
                _logger);

        var translator = SettingsBoundTranslator<SqliteCommand>.Bind(SqliteDataCommandTranslators.ByName(command.CommandType), TranslationSettings);
        if (string.Equals(translator.Name, "NotFound", StringComparison.Ordinal))
        {
            return await ExecuteWithoutTranslator<T>(command, container, cancellationToken).ConfigureAwait(false);
        }

        var translationResult = await TranslatorOperations.Translate(translator, command, container, _logger, () => translator.Translate(command, container, _logger, cancellationToken))
            .ConfigureAwait(false);

        if (!translationResult.IsSuccess || translationResult.Value == null)
        {
            return translationResult.Messages.Any()
                ? translationResult.ToNewResult<T>()
                : GenericResult<T>.Failure(SqliteDataResultCodes.ByName("ExecutionFailed"), _logger);
        }

        // A write that reports its unmatched keys (FDW-4988) answers its result sets, read apart on this unit's connection and transaction.
        if (UnmatchedKeysAnswer.Applies<T>(command))
        {
            var native = translationResult.Value;
            return await UnmatchedKeysAnswer.Execute<T>(command, _logger, () => ExecuteNativeSets(native, container, cancellationToken)).ConfigureAwait(false);
        }

        return await ExecuteNative<T>(translationResult.Value, container, cancellationToken)
            .ConfigureAwait(false);
    }

    // Runs a native command on this unit's connection and transaction and reads its result sets apart (FDW-4988).
    private async Task<IGenericResult<IReadOnlyList<IReadOnlyList<IReadOnlyDictionary<string, object?>>>>> ExecuteNativeSets(SqliteCommand command, IStorageContainer container, CancellationToken cancellationToken)
    {
        command.Connection = _connection;
        command.Transaction = _transaction;
        try
        {
            using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            return await SqliteConnection.ReadResultSets(reader, container, _logger, cancellationToken).ConfigureAwait(false);
        }
        catch (SqliteException ex)
        {
            return GenericResult<IReadOnlyList<IReadOnlyList<IReadOnlyDictionary<string, object?>>>>.Failure(
                ExceptionResultExtensions.FlattenException(ex).Prepend(SqliteErrorHandlers.FailureMessage(_logger, ex, _connectionName)));
        }
        catch (Exception ex)
        {
            return GenericResult<IReadOnlyList<IReadOnlyList<IReadOnlyDictionary<string, object?>>>>.Failure(SqliteConnectionLog.ExecutionFailedWithException(_logger, ex, _connectionName));
        }
    }

    /// <inheritdoc/>
    public async Task<IGenericResult> Execute(
        IDataCommand command,
        IDataContainer container,
        CancellationToken cancellationToken = default)
    {
        var result = await Execute<object>(command, container, cancellationToken).ConfigureAwait(false);
        return result.IsSuccess ? GenericResult.Success() : result;
    }

    // A command that declares an expansion runs the simpler commands it expands into, each on this unit's connection and
    // transaction, so a rollback undoes them together. One that assembles its own result is answered from what its steps
    // answered, the rows they read or wrote included.
    private async Task<IGenericResult<T>> ExecuteWithoutTranslator<T>(IDataCommand command, IDataContainer container, CancellationToken cancellationToken)
    {
        if (command is IAssembledExpandableDataCommand<T> assembled)
            return await CommandExpansion.RunAssembled(
                assembled,
                container,
                (step, token) => Execute<int>(step, container, token),
                (step, token) => Execute<IReadOnlyList<IReadOnlyDictionary<string, object?>>>(step, container, token),
                _logger,
                cancellationToken).ConfigureAwait(false);

        return command is IExpandableDataCommand expandable
            ? await CommandExpansion.Run<T>(expandable, container, (step, token) => Execute<int>(step, container, token), _logger, cancellationToken)
                .ConfigureAwait(false)
            : GenericResult<T>.Failure(SqliteDataResultCodes.ByName("InvalidCommandType"), _logger);
    }

    private async Task<IGenericResult<T>> ExecuteNative<T>(
        SqliteCommand command,
        IStorageContainer container,
        CancellationToken cancellationToken)
    {
        command.Connection = _connection;
        command.Transaction = _transaction;

        try
        {
            // A result of rows asks for the rows a command read or wrote (a query, or an insert with RETURNING), one dictionary each.
            if (typeof(T) == typeof(IReadOnlyList<IReadOnlyDictionary<string, object?>>))
            {
                using var rowsReader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                var rows = await SqliteConnection.ReadDictionaryRows(rowsReader, container, _logger, cancellationToken).ConfigureAwait(false);
                return rows.IsFailure ? rows.ToNewResult<T>() : GenericResult<T>.Success((T)(object)rows.Value!);
            }

            var isQuery = command.CommandText.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase);

            if (!isQuery)
            {
                var rowsAffected = await SqliteRowsWritten.Run(command, _connection, cancellationToken).ConfigureAwait(false);
                return GenericResult<T>.Success(SqliteConnection.ConvertScalarResult<T>(rowsAffected));
            }

            using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            return await SqliteConnection.MapReaderToTypeInternal<T>(reader, container, _logger, cancellationToken).ConfigureAwait(false);
        }
        catch (SqliteException ex)
        {
            return GenericResult<T>.Failure(
                ExceptionResultExtensions.FlattenException(ex).Prepend(SqliteErrorHandlers.FailureMessage(_logger, ex, _connectionName)));
        }
        catch (Exception ex)
        {
            return GenericResult<T>.Failure(
                SqliteConnectionLog.ExecutionFailedWithException(_logger, ex, _connectionName));
        }
    }

    /// <inheritdoc/>
    public async Task<IGenericResult> Commit(CancellationToken cancellationToken = default)
    {
        SqliteConnectionLog.TraceTransactionCommitEntry(_logger, _connectionName);

        if (_disposed)
            return GenericResult.Failure(SqliteDataResultCodes.ByName("TransactionDisposed"), _logger);

        try
        {
            await _transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            SqliteConnectionLog.TransactionCommitted(_logger, _connectionName);
            return GenericResult.Success();
        }
        catch (Exception ex)
        {
            // Why here too: SQLite checks a deferred foreign key at the commit (FDW-10657).
            return GenericResult.Failure(
                SqliteErrorHandlers.FailureMessage(_logger, ex, _connectionName));
        }
    }

    /// <inheritdoc/>
    public async Task<IGenericResult> Rollback(CancellationToken cancellationToken = default)
    {
        SqliteConnectionLog.TraceTransactionRollbackEntry(_logger, _connectionName);

        if (_disposed)
            return GenericResult.Success(); // Already cleaned up — rollback is implicitly complete.

        try
        {
            await _transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            SqliteConnectionLog.TransactionRolledBack(_logger, _connectionName, "explicit rollback");
            return GenericResult.Success();
        }
        catch (Exception ex)
        {
            return GenericResult.Failure(
                SqliteConnectionLog.ExecutionFailedWithException(_logger, ex, _connectionName));
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        _disposed = true;

        try
        {
            // Why: Implicit rollback on dispose ensures exception paths that skip explicit Rollback()
            // are still safe — the transaction is never silently committed.
            await _transaction.RollbackAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // Why: transaction may already be committed or connection broken; SQLite cleans up on
            // its end. Log-and-swallow — disposal must not throw, but the exception must be observed.
            SqliteConnectionLog.DisposeRollbackFailed(_logger, ex, _connectionName);
        }
        finally
        {
            _transaction.Dispose();
            await _connection.DisposeAsync().ConfigureAwait(false);
        }
    }
}
