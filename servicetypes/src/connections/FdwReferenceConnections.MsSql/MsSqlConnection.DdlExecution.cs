using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Services.Connections.MsSql.Logging;
using Microsoft.Data.SqlClient;

namespace FdwReferenceConnections.MsSql;

/// <summary>
/// SQL Server runs the statements of a DDL script on its database (FDW-3617): each one in order, all in one transaction, so that either
/// every statement is applied or none is.
/// </summary>
public sealed partial class MsSqlConnection
{
    /// <summary>
    /// Runs the statements, in order and in one transaction. A statement is what the engine accepts: no batch separator.
    /// </summary>
    /// <param name="statements">The statements, written by the SQL Server DDL generator.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A success once every statement ran and the transaction committed; otherwise the failure of the first that did not, after the transaction was rolled back.</returns>
    public async Task<IGenericResult> ExecuteStatements(IReadOnlyList<string> statements, CancellationToken cancellationToken = default)
    {
        var current = string.Empty;
        try
        {
            var opened = await OpenSession(cancellationToken).ConfigureAwait(false);
            if (opened.IsFailure || opened.Value is null)
                return opened;

            await using var session = opened.Value;
            var sqlConnection = session.Connection;
            await using var transaction = (SqlTransaction)await sqlConnection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            foreach (var statement in statements)
            {
                current = statement;
                await using var sqlCommand = new SqlCommand(statement, sqlConnection, transaction) { CommandTimeout = _commandTimeoutSeconds };
                await sqlCommand.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return GenericResult.Success();
        }
        catch (SqlException ex)
        {
            // Why nothing is rolled back by hand: the transaction is disposed unfinished, and the engine rolls an uncommitted transaction back.
            return GenericResult.Failure(MsSqlConnectionLogger.SqlExecutionError(Logger, current, ex.Message, ex.Number));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return GenericResult.Failure(MsSqlConnectionLogger.SqlExecutionFailedWithMessage(Logger, ex, current));
        }
    }
}
