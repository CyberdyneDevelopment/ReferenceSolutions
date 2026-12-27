using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Commands.Data.Abstractions;
using Fdw.Commands.Data.Abstractions.Timeouts;
using Fdw.Data.Abstractions;
using Fdw.Data.MsSql;
using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.Connections;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.MsSql.Logging;
using Fdw.Services.Connections.Sql;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Fdw.Services.Connections.MsSql.ErrorHandlers;


namespace FdwReferenceConnections.MsSql;

/// <summary>
/// Holds an open <see cref="SqlConnection"/> and a live <see cref="SqlTransaction"/>.
/// All Execute calls run inside that transaction. Commit or Rollback to end the scope.
/// </summary>
/// <remarks>
/// Created exclusively by <see cref="MsSqlConnection.BeginTransaction"/>. The
/// <c>MsSqlConnection</c> itself continues to pool-per-call for non-transactional
/// operations; only the commands submitted through this scope share the one connection.
/// </remarks>
[ExcludeFromCodeCoverage] // Excluded: requires SQL Server connection
internal sealed class MsSqlDataConnectionTransaction : IDataConnectionTransaction
{
    private readonly SqlConnection _connection;
    private SqlTransaction _transaction;
    private readonly ILogger _logger;
    private readonly string _connectionName;
    private readonly int _maxSerialInsert;
    private readonly int _commandTimeoutSeconds;
    private readonly BulkCopyWriter _bulkCopy;
    // The commands given a timeout of their own, with who set it, as the connection holds them (FDW-10217). Weak, so a command that is gone takes its entry with it.
    private readonly ConditionalWeakTable<SqlCommand, string> _limitOwners = new();
    private bool _disposed;

    /// <summary>
    /// Gets the setting the connection tells its translators, or null when it states none (FDW-4267). The unit of work translates through the same setting as the
    /// connection does outside a unit of work.
    /// </summary>
    internal required TranslationSettings TranslationSettings { get; init; }

    /// <summary>Gets how a bulk copy inside this unit of work runs: the connection's settings (FDW-4959).</summary>
    internal required MsSqlBulkCopySettings BulkCopySettings { get; init; }

    /// <summary>Gets the session the unit of work runs on and gives back at its end; null when it was handed a connection alone.</summary>
    internal MsSqlSession? Session { get; init; }

    /// <summary>Copies a planned bulk insert on the unit of work's connection and transaction; the default is <see cref="MsSqlBulkCopy.Write"/>.</summary>
    internal delegate Task<int> BulkCopyWriter(
        MsSqlBulkCopyPlan plan, MsSqlBulkCopySettings settings, SqlConnection connection, SqlTransaction? transaction, CancellationToken cancellationToken);

    internal MsSqlDataConnectionTransaction(
        SqlConnection connection,
        SqlTransaction transaction,
        ILogger logger,
        string connectionName,
        int maxSerialInsert,
        int commandTimeoutSeconds)
        : this(connection, transaction, logger, connectionName, maxSerialInsert, commandTimeoutSeconds, MsSqlBulkCopy.Write)
    {
    }

    // The writer is a parameter so the offline tests can see that a bulk insert above the limit is copied on this unit of work's
    // connection and transaction without a SQL Server to copy into.
    internal MsSqlDataConnectionTransaction(
        SqlConnection connection,
        SqlTransaction transaction,
        ILogger logger,
        string connectionName,
        int maxSerialInsert,
        int commandTimeoutSeconds,
        BulkCopyWriter bulkCopy)
    {
        _connection = connection;
        _transaction = transaction;
        _logger = logger;
        _connectionName = connectionName;
        _maxSerialInsert = maxSerialInsert;
        _commandTimeoutSeconds = commandTimeoutSeconds;
        _bulkCopy = bulkCopy;
    }

    /// <inheritdoc />
    public bool IsActive => !_disposed && _transaction != null;

    /// <inheritdoc />
    public async Task<IGenericResult<T>> Execute<T>(
        IDataCommand command,
        IDataContainer container,
        CancellationToken cancellationToken = default)
    {
        if (_disposed)
            return GenericResult<T>.Failure(MsSqlConnectionLogger.ExecutionFailed(_logger));

        // A command that asks for the bulk route takes it inside this unit of work, on its connection and transaction (FDW-1152).
        if (MsSqlBulkRoute.Takes(command, container, _maxSerialInsert, TranslationSettings.MaxParametersBeforeTempTable))
            return await ExecuteBulk<T>(command, container, cancellationToken).ConfigureAwait(false);

        // A large set-based write is staged by bulk copy on this unit's connection and transaction (FDW-4958).
        if (MsSqlBulkRoute.TakesStaged(command, container, _maxSerialInsert, TranslationSettings.MaxParametersBeforeTempTable))
            return await ExecuteStaged<T>(command, container, cancellationToken).ConfigureAwait(false);

        var translator = SettingsBoundTranslator<SqlCommand>.Bind(MsSqlDataCommandTranslators.ByName(command.CommandType), TranslationSettings);
        if (string.Equals(translator.Name, "NotFound", StringComparison.Ordinal) ||
            !string.Equals(translator.Name, command.CommandType, StringComparison.Ordinal))
        {
            return await ExecuteWithoutTranslator<T>(command, container, cancellationToken).ConfigureAwait(false);
        }

        // Why (Stage 3): the container is built complete — its Schema is a synchronous projection over
        // its IDataField child nodes, so there is no materialization step. The container is passed
        // directly to the translator and the native execute (same fix applied to ConnectionBase.Execute).
        // The container's type states every operation the command performs: asked and translated in one call, as in the connection's own execute (FDW-6682).
        var translationResult = await TranslatorOperations.Translate(translator, command, container, _logger, () => translator.Translate(command, container, _logger, cancellationToken))
            .ConfigureAwait(false);
        if (!translationResult.IsSuccess || translationResult.Value == null)
        {
            return translationResult.Messages.Any()
                ? translationResult.ToNewResult<T>()
                : GenericResult<T>.Failure(MsSqlConnectionLogger.ExecutionFailed(_logger));
        }

        Limit(command, translationResult.Value);

        // A write that reports its unmatched keys (FDW-4988) answers its result sets, read apart on this unit's connection and transaction.
        if (UnmatchedKeysAnswer.Applies<T>(command))
            return await ExecuteAnswer<T>(command, translationResult.Value, container, cancellationToken).ConfigureAwait(false);

        return await ExecuteNative<T>(translationResult.Value, container, cancellationToken)
            .ConfigureAwait(false);
    }

    // Gives the native command the timeout its data command carries (FDW-10217), as ConnectionBase does outside a unit of work; one that carries none is left to Attach.
    // internal only so the offline tests can see the timeout the command is given.
    internal void Limit(IDataCommand command, SqlCommand native)
    {
        if (!CommandTimeoutPolicy.TryGet(command, out var timeout, out var owner))
            return;

        native.CommandTimeout = MsSqlConnection.WholeSeconds(timeout);
        _limitOwners.AddOrUpdate(native, owner);
    }

    // The transaction owns the open connection: a command runs inside it only when it is given both. One with no timeout of its own takes the connection's.
    private void Attach(SqlCommand command)
    {
        command.Connection = _connection;
        command.Transaction = _transaction;
        if (!_limitOwners.TryGetValue(command, out _))
            command.CommandTimeout = _commandTimeoutSeconds;
    }

    // What a failed command says, with the seconds it was given and who set them first when it outran them.
    private IReadOnlyList<IGenericMessage> FailureMessages(SqlCommand command, SqlException exception)
        => MsSqlConnection.TimeoutFirst(
            _logger, exception.Number, _connectionName, command.CommandTimeout, command.CommandText,
            _limitOwners.TryGetValue(command, out var owner) ? owner : string.Empty,
            SqlErrorHandlers.FailureMessages(_logger, exception, command.CommandText));

    // The answer of a write that reports its unmatched keys (FDW-4988), its result sets read on this unit's connection and transaction.
    private Task<IGenericResult<T>> ExecuteAnswer<T>(IDataCommand command, SqlCommand native, IStorageContainer container, CancellationToken cancellationToken) =>
        UnmatchedKeysAnswer.Execute<T>(command, _logger, () => ExecuteNativeSets(native, container, cancellationToken));

    // Runs a native command on this unit's connection and transaction and reads its result sets apart (FDW-4988).
    private async Task<IGenericResult<IReadOnlyList<IReadOnlyList<IReadOnlyDictionary<string, object?>>>>> ExecuteNativeSets(
        SqlCommand command, IStorageContainer container, CancellationToken cancellationToken)
    {
        Attach(command);
        try
        {
            using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            return await MsSqlConnection.ReadResultSets(reader, container, _logger, cancellationToken).ConfigureAwait(false);
        }
        catch (SqlException ex)
        {
            MsSqlConnectionLogger.SqlExecutionError(_logger, command.CommandText, ex.Message, ex.Number);
            return GenericResult<IReadOnlyList<IReadOnlyList<IReadOnlyDictionary<string, object?>>>>.Failure(FailureMessages(command, ex));
        }
        catch (Exception ex)
        {
            MsSqlConnectionLogger.ExecutionException(_logger, command.CommandText, ex.Message);
            return GenericResult<IReadOnlyList<IReadOnlyList<IReadOnlyDictionary<string, object?>>>>.Failure(
                MsSqlConnectionLogger.SqlExecutionFailedWithMessage(_logger, ex, command.CommandText));
        }
    }

    /// <inheritdoc />
    public async Task<IGenericResult> Execute(
        IDataCommand command,
        IDataContainer container,
        CancellationToken cancellationToken = default)
    {
        var result = await Execute<object>(command, container, cancellationToken)
            .ConfigureAwait(false);
        return result.IsSuccess
            ? GenericResult.Success()
            : result;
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
            : GenericResult<T>.Failure(MsSqlConnectionLogger.ExecutionFailed(_logger));
    }

    // The bulk route inside the unit of work: the rows are copied on the unit's own connection with its live transaction, so a
    // rollback undoes them with the rest. The session context was set once when the unit began.
    private async Task<IGenericResult<T>> ExecuteBulk<T>(IDataCommand command, IDataContainer container, CancellationToken cancellationToken)
    {
        var plan = MsSqlBulkRoute.Plan(command, container, _logger, _connectionName, _maxSerialInsert, TranslationSettings.MaxParametersBeforeTempTable, inTransaction: true);
        if (!plan.IsSuccess || plan.Value is null)
            return plan.ToNewResult<T>();

        var copyText = $"BULK INSERT INTO {plan.Value.Destination}";
        try
        {
            var copied = await _bulkCopy(plan.Value, BulkCopySettings, _connection, _transaction, cancellationToken).ConfigureAwait(false);
            MsSqlConnectionLogger.SqlCommandExecuted(_logger, copyText, copied);
            return GenericResult<T>.Success(MsSqlConnection.ConvertScalarResult<T>(copied));
        }
        catch (SqlException ex)
        {
            MsSqlConnectionLogger.SqlExecutionError(_logger, copyText, ex.Message, ex.Number);
            return GenericResult<T>.Failure(SqlErrorHandlers.FailureMessages(_logger, ex, copyText));
        }
        catch (Exception ex)
        {
            MsSqlConnectionLogger.ExecutionException(_logger, copyText, ex.Message);
            return GenericResult<T>.Failure(MsSqlConnectionLogger.BulkCopyFailed(_logger, ex));
        }
    }

    // The staged route (FDW-4958): the temporary table is created like the target, the rows are bulk copied into it with the connection's settings,
    // then the statement indexes it, applies the write and drops it. Every step runs on this unit's connection and transaction, so a rollback undoes
    // them together.
    private async Task<IGenericResult<T>> ExecuteStaged<T>(IDataCommand command, IDataContainer container, CancellationToken cancellationToken)
    {
        var staged = MsSqlBulkRoute.Stage(command, container, _logger, _connectionName, _maxSerialInsert, TranslationSettings.MaxParametersBeforeTempTable, inTransaction: true);
        if (!staged.IsSuccess || staged.Value is null)
            return staged.ToNewResult<T>();

        using var create = new SqlCommand(staged.Value.CreateSql);
        Limit(command, create);
        Limit(command, staged.Value.Statement);
        var created = await ExecuteNative<int>(create, container, cancellationToken).ConfigureAwait(false);
        if (created.IsFailure)
            return created.ToNewResult<T>();

        var copyText = $"BULK INSERT INTO {staged.Value.Copy.Destination}";
        try
        {
            var copied = await _bulkCopy(staged.Value.Copy, BulkCopySettings, _connection, _transaction, cancellationToken).ConfigureAwait(false);
            MsSqlConnectionLogger.SqlCommandExecuted(_logger, copyText, copied);
        }
        catch (SqlException ex)
        {
            MsSqlConnectionLogger.SqlExecutionError(_logger, copyText, ex.Message, ex.Number);
            return GenericResult<T>.Failure(SqlErrorHandlers.FailureMessages(_logger, ex, copyText));
        }
        catch (Exception ex)
        {
            MsSqlConnectionLogger.ExecutionException(_logger, copyText, ex.Message);
            return GenericResult<T>.Failure(MsSqlConnectionLogger.BulkCopyFailed(_logger, ex));
        }

        return UnmatchedKeysAnswer.Applies<T>(command)
            ? await ExecuteAnswer<T>(command, staged.Value.Statement, container, cancellationToken).ConfigureAwait(false)
            : await ExecuteNative<T>(staged.Value.Statement, container, cancellationToken).ConfigureAwait(false);
    }

    // internal only so the offline tests can see the timeout the command is given.
    internal async Task<IGenericResult<T>> ExecuteNative<T>(
        SqlCommand command,
        IStorageContainer container,
        CancellationToken cancellationToken)
    {
        Attach(command);

        try
        {
            // A result of rows asks for the rows a command read or wrote (a query, or an insert with OUTPUT), one dictionary each.
            if (typeof(T) == typeof(IReadOnlyList<IReadOnlyDictionary<string, object?>>))
            {
                using var rowsReader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                var rows = await MsSqlConnection.ReadDictionaryRows(rowsReader, container, _logger, cancellationToken).ConfigureAwait(false);
                return rows.IsFailure ? rows.ToNewResult<T>() : GenericResult<T>.Success((T)(object)rows.Value!);
            }

            var isQuery = command.CommandType == System.Data.CommandType.StoredProcedure
                || command.CommandText.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase);
            if (!isQuery)
            {
                var rowsAffected = await command.ExecuteNonQueryAsync(cancellationToken)
                    .ConfigureAwait(false);
                return GenericResult<T>.Success(MsSqlConnection.ConvertScalarResult<T>(rowsAffected));
            }

            using var reader = await command.ExecuteReaderAsync(cancellationToken)
                .ConfigureAwait(false);
            return await MsSqlConnection.MapReaderToTypeInternal<T>(reader, container, _logger, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (SqlException ex)
        {
            MsSqlConnectionLogger.SqlExecutionError(_logger, command.CommandText, ex.Message, ex.Number);
            return GenericResult<T>.Failure(FailureMessages(command, ex));
        }
        catch (Exception ex)
        {
            MsSqlConnectionLogger.ExecutionException(_logger, command.CommandText, ex.Message);
            return GenericResult<T>.Failure(
                MsSqlConnectionLogger.SqlExecutionFailedWithMessage(_logger, ex, command.CommandText));
        }
    }

    /// <inheritdoc />
    public async Task<IGenericResult> Commit(CancellationToken cancellationToken = default)
    {
        if (_disposed)
            return GenericResult.Failure(MsSqlConnectionLogger.ExecutionFailed(_logger));

        try
        {
            await _transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            MsSqlConnectionLogger.TransactionCommitted(_logger, _connectionName);
            return GenericResult.Success();
        }
        catch (Exception ex)
        {
            return GenericResult.Failure(
                MsSqlConnectionLogger.TransactionCommitFailed(_logger, _connectionName, ex.Message));
        }
    }

    /// <inheritdoc />
    public async Task<IGenericResult> Rollback(CancellationToken cancellationToken = default)
    {
        if (_disposed)
            return GenericResult.Success(); // Already cleaned up — rollback is implicitly complete.

        try
        {
            await _transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            MsSqlConnectionLogger.TransactionRolledBack(_logger, _connectionName);
            return GenericResult.Success();
        }
        catch (Exception ex)
        {
            // Why: An explicit Rollback() that throws must surface to the caller — swallowing it
            // would hide a transaction that may not have been undone. (Implicit rollback on dispose
            // is handled separately in DisposeAsync, which SQL Server treats as a rollback anyway.)
            return GenericResult.Failure(
                MsSqlConnectionLogger.TransactionRollbackFailed(_logger, _connectionName, ex.Message));
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        _disposed = true;

        // Why: Implicit rollback on dispose ensures exception paths that skip explicit
        // Rollback() are still safe — the transaction is never silently committed.
        try
        {
            await _transaction.RollbackAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // Why: transaction may already be in a terminal state (committed, rolled back, or
            // connection broken). SQL Server cleans up on its end in all these cases, so no
            // further action is possible here. Logged at Debug so the exception is observed
            // without alarming operators with expected disposal-path noise.
            MsSqlConnectionLogger.TransactionDisposeRollbackIgnored(_logger, ex, _connectionName, ex.Message);
        }
        finally
        {
            _transaction.Dispose();
            if (Session is { } session)
                await session.DisposeAsync().ConfigureAwait(false);
            else
                await _connection.DisposeAsync().ConfigureAwait(false);
        }
    }
}
