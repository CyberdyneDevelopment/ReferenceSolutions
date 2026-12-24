using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using SQLitePCL;
using SqliteAdoConnection = Microsoft.Data.Sqlite.SqliteConnection;

namespace FdwReferenceConnections.Sqlite;

/// <summary>
/// Runs a SQLite command that returns no rows and answers the rows it inserted, updated or deleted (FDW-5127).
/// </summary>
/// <remarks>
/// ExecuteNonQuery's count is not that number for a batch. Microsoft.Data.Sqlite adds <c>sqlite3_changes()</c> after every statement that returns no
/// columns, and <c>sqlite3_changes()</c> keeps the last write's count through SAVEPOINT, RELEASE and DDL. A set-based write
/// (<c>SAVEPOINT; write; RELEASE</c>) therefore reported the previous write's count plus its own twice. The difference in
/// <c>sqlite3_total_changes()</c> around the command counts only the rows its INSERT, UPDATE and DELETE statements wrote, including any a trigger on the
/// target writes.
/// </remarks>
internal static class SqliteRowsWritten
{
    /// <summary>Runs <paramref name="command"/> on <paramref name="connection"/> and answers the rows it wrote.</summary>
    /// <param name="command">The command; it returns no rows.</param>
    /// <param name="connection">The open connection the command runs on.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The rows the command inserted, updated or deleted.</returns>
    internal static async Task<int> Run(SqliteCommand command, SqliteAdoConnection connection, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(connection);
        if (connection.Handle is not { } handle)
            throw new InvalidOperationException("The SQLite connection a command runs on is open, so it has a handle");

        var before = raw.sqlite3_total_changes(handle);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return raw.sqlite3_total_changes(handle) - before;
    }
}
