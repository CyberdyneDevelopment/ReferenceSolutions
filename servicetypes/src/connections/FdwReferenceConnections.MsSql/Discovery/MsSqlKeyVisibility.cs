using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Messages;
using Fdw.Services.Connections.MsSql.Logging;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.MsSql.Discovery;

/// <summary>
/// Tells a table that has no key from a table whose key the login cannot see (FDW-6309).
/// </summary>
/// <remarks>
/// Why this exists: the catalog views the discovery reads list a key only to a login that has a permission on its table, and answer with
/// no row, not an error, to one that has not. A discovery that read no key could mean either, and an empty list of keys reads as a table
/// with none. SQL Server also answers <c>OBJECTPROPERTY(..., 'TableHasPrimaryKey')</c> and <c>'TableHasForeignKey'</c>, null when the login
/// cannot see the table's metadata, so a table reported to have a key whose key rows were not read is said, once, by name.
/// </remarks>
public static class MsSqlKeyVisibility
{
    private const string TableKeyPropertiesQuery = @"
        SELECT s.name AS SchemaName, t.name AS TableName,
            OBJECTPROPERTY(t.object_id, 'TableHasPrimaryKey') AS HasPrimaryKey,
            OBJECTPROPERTY(t.object_id, 'TableHasForeignKey') AS HasForeignKey
        FROM sys.tables t
        JOIN sys.schemas s ON t.schema_id = s.schema_id
        WHERE s.name NOT IN ('sys', 'INFORMATION_SCHEMA', 'guest')
        ORDER BY s.name, t.name";

    /// <summary>
    /// Reads what SQL Server says of the keys of each table.
    /// </summary>
    /// <param name="connection">An open connection.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>One row for each table the login can name.</returns>
    [ExcludeFromCodeCoverage] // Excluded: needs SQL Server; a cancelled token is tested through a closed connection.
    public static async Task<IReadOnlyList<TableKeyProperties>> ReadProperties(SqlConnection connection, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connection);

        using var command = new SqlCommand(TableKeyPropertiesQuery, connection);
        using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var rows = new List<TableKeyProperties>();
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            rows.Add(new TableKeyProperties(
                reader.GetString(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : Convert.ToInt32(reader.GetValue(2), System.Globalization.CultureInfo.InvariantCulture),
                reader.IsDBNull(3) ? null : Convert.ToInt32(reader.GetValue(3), System.Globalization.CultureInfo.InvariantCulture)));
        }

        return rows;
    }

    /// <summary>
    /// Compares what SQL Server says of each table's keys with the keys the discovery read.
    /// </summary>
    /// <param name="properties">What SQL Server says, for the tables the discovery covers.</param>
    /// <param name="primaryKeyRead">Whether the discovery read a primary key for a table, by schema and name.</param>
    /// <param name="foreignKeysRead">Whether the discovery read a foreign key for a table, by schema and name.</param>
    /// <param name="foreignKeysAsked">Whether the discovery was asked to read foreign keys; when it was not, their absence says nothing.</param>
    /// <param name="logger">The logger the messages are built with.</param>
    /// <returns>
    /// One coded warning for each table whose keys the login cannot see, whose primary key was reported and not read, or whose foreign
    /// keys were reported and not read; empty when every key SQL Server reports was read.
    /// </returns>
    public static IReadOnlyList<IGenericMessage> Check(
        IReadOnlyList<TableKeyProperties> properties,
        Func<string, string, bool> primaryKeyRead,
        Func<string, string, bool> foreignKeysRead,
        bool foreignKeysAsked,
        ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(properties);
        ArgumentNullException.ThrowIfNull(primaryKeyRead);
        ArgumentNullException.ThrowIfNull(foreignKeysRead);
        ArgumentNullException.ThrowIfNull(logger);

        var warnings = new List<IGenericMessage>();
        foreach (var table in properties)
        {
            if (table.HasPrimaryKey is null || table.HasForeignKey is null)
            {
                warnings.Add(MsSqlSchemaDiscoveryLog.KeyMetadataHidden(logger, table.Schema, table.Table));
                continue;
            }

            if (table.HasPrimaryKey == 1 && !primaryKeyRead(table.Schema, table.Table))
                warnings.Add(MsSqlSchemaDiscoveryLog.PrimaryKeyNotRead(logger, table.Schema, table.Table));

            if (foreignKeysAsked && table.HasForeignKey == 1 && !foreignKeysRead(table.Schema, table.Table))
                warnings.Add(MsSqlSchemaDiscoveryLog.ForeignKeysNotRead(logger, table.Schema, table.Table));
        }

        return warnings;
    }
}
