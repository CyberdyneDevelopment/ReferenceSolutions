using Fdw.Commands.Data.Abstractions;

namespace FdwReferenceConnections.Script;

/// <summary>The SQL that finds the tables of a maintenance command in a SQL Server catalog (FDW-10372).</summary>
internal static class MsSqlMaintainedTables
{
    /// <summary>
    /// Writes the common table expression <c>Wanted ([Path], [Name], [object_id])</c>. A listed table that does not exist has a null <c>object_id</c>.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <returns>The expression, with its <c>WITH</c>.</returns>
    public static string Expression(TableMaintenanceCommandBase command) => command.AllTables
        ? """
          WITH Wanted ([Path], [Name], [object_id]) AS (
              SELECT s.[name], t.[name], t.[object_id]
              FROM sys.tables AS t
              JOIN sys.schemas AS s ON s.[schema_id] = t.[schema_id]
              WHERE t.is_ms_shipped = 0 AND t.is_external = 0)
          """
        : $"""
          WITH Wanted ([Path], [Name], [object_id]) AS (
              SELECT r.[Path], r.[Name], t.[object_id]
              FROM {RequestedTables.Clause(command.Tables)} AS r ([Path], [Name])
              LEFT JOIN sys.schemas AS s ON s.[name] = r.[Path]
              LEFT JOIN sys.tables AS t ON t.[schema_id] = s.[schema_id] AND t.[name] = r.[Name])
          """;
}
