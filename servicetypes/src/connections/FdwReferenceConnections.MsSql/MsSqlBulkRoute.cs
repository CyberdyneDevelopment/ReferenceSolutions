using System;
using Fdw.Commands.Data.Abstractions;
using Fdw.Commands.Data.Abstractions.Logging;
using Fdw.Data.Abstractions;
using Fdw.Data.MsSql;
using Fdw.Results;
using Fdw.Services.Connections;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.MsSql;

/// <summary>
/// The bulk route of a SQL Server command (FDW-1152): the decision to take it, shared by the connection and its unit of work so
/// they route alike.
/// </summary>
internal static class MsSqlBulkRoute
{
    private const string Insert = "Insert";

    // Asked first: a command that would not take the bulk route even if no row could run serially has no use for it, and its
    // container is not sized. Every data command answers; only an insert with rows answers yes.
    private const int NoSerialRows = 0;

    /// <summary>
    /// Says whether the command takes the bulk route into <paramref name="container"/> on a connection that lets an insert run
    /// serially up to <paramref name="maxSerialInsert"/> rows (<see cref="SerialLimit"/>).
    /// </summary>
    internal static bool Takes(IDataCommand command, IStorageContainer container, int maxSerialInsert, int maxParametersBeforeTempTable)
        => command is IDatabaseConnectionCommand routed
           && routed.ReroutesToBulk(NoSerialRows)
           && routed.ReroutesToBulk(SerialLimit(container, maxSerialInsert, maxParametersBeforeTempTable));

    /// <summary>
    /// The most rows an insert into <paramref name="container"/> runs serially: the connection's configured
    /// <paramref name="maxSerialInsert"/>, or fewer when one request cannot carry that many rows of this container's columns within the connection's
    /// <paramref name="maxParametersBeforeTempTable"/>. Rows
    /// beyond it go to the bulk copy, which has no such limit (FDW-1173, FDW-4267).
    /// </summary>
    internal static int SerialLimit(IStorageContainer container, int maxSerialInsert, int maxParametersBeforeTempTable)
        => Math.Min(maxSerialInsert, MsSqlInsertTranslator.RowsPerRequest(container, maxParametersBeforeTempTable));

    /// <summary>
    /// Says whether a set-based write (a bulk upsert, update or delete) is staged by bulk copy (FDW-4958): it carries more rows than an insert into
    /// <paramref name="container"/> runs serially (<see cref="SerialLimit"/>), and its translator can stage. A batch up to that is sent inline.
    /// </summary>
    internal static bool TakesStaged(IDataCommand command, IStorageContainer container, int maxSerialInsert, int maxParametersBeforeTempTable)
        => command is ISetBasedRowsCommand rows
           && MsSqlDataCommandTranslators.ByName(command.CommandType) is IMsSqlStagingTranslator
           && rows.RowCount > SerialLimit(container, maxSerialInsert, maxParametersBeforeTempTable);

    /// <summary>Plans the staged write of a command that takes the staged route (<see cref="TakesStaged"/>), or says why it cannot be written.</summary>
    internal static IGenericResult<MsSqlStagedWrite> Stage(
        IDataCommand command, IStorageContainer container, ILogger logger, string connectionName, int maxSerialInsert, int maxParametersBeforeTempTable, bool inTransaction)
    {
        if (MsSqlDataCommandTranslators.ByName(command.CommandType) is not IMsSqlStagingTranslator staging)
        {
            return GenericResult<MsSqlStagedWrite>.Failure(DatabaseCommandLog.BulkRouteUnavailable(
                logger, command.CommandType, connectionName, "no SQL Server translator stages this command"));
        }

        DatabaseCommandLog.BulkRouteChosen(
            logger, command.CommandType, connectionName, SerialLimit(container, maxSerialInsert, maxParametersBeforeTempTable), inTransaction ? " in a unit of work" : string.Empty);

        // The container's type states every operation the command performs, as on every route that translates a command: asked and staged in one call (FDW-6682).
        return TranslatorOperations.Translate(staging, command, container, logger, () => staging.Stage(command, container, logger));
    }

    /// <summary>
    /// Plans the bulk copy of a command that takes the bulk route, or says why it cannot: this connection's bulk mode copies
    /// inserts only, and the failure is a coded result naming the command and the connection.
    /// </summary>
    internal static IGenericResult<MsSqlBulkCopyPlan> Plan(
        IDataCommand command, IStorageContainer container, ILogger logger, string connectionName, int maxSerialInsert, int maxParametersBeforeTempTable, bool inTransaction)
    {
        if (!string.Equals(command.CommandType, Insert, StringComparison.Ordinal))
        {
            return GenericResult<MsSqlBulkCopyPlan>.Failure(DatabaseCommandLog.BulkRouteUnavailable(
                logger, command.CommandType, connectionName, "the SQL Server bulk mode copies inserts only"));
        }

        DatabaseCommandLog.BulkRouteChosen(
            logger, command.CommandType, connectionName, SerialLimit(container, maxSerialInsert, maxParametersBeforeTempTable), inTransaction ? " in a unit of work" : string.Empty);

        // The bulk copy is an insert, so the container's type must state Insert: asked and planned in one call (FDW-6682).
        return TranslatorOperations.Translate(MsSqlDataCommandTranslators.ByName(command.CommandType), command, container, logger, () => MsSqlInsertTranslator.Plan(command, container, logger));
    }
}
