using Fdw.Collections.Attributes;
using Fdw.Commands.Data;
using Fdw.Commands.Data.Abstractions;
using Fdw.Services.Connections.Abstractions;

namespace FdwReferenceConnections.Script;

/// <summary>Reorganizes or rebuilds the indexes of a SQL Server database by how fragmented each one is (FDW-10372).</summary>
/// <remarks>Rowstore indexes only. A rebuild is offline, so it blocks the table's writers while it runs.</remarks>
[TypeOption(typeof(MsSqlMaintenanceTranslators), "RebuildIndexes")]
public sealed class MsSqlRebuildIndexesTranslator : MaintenanceTranslatorBase
{
    /// <summary>Initializes a new instance of the <see cref="MsSqlRebuildIndexesTranslator"/> class.</summary>
    public MsSqlRebuildIndexesTranslator() : base("RebuildIndexes")
    {
    }

    /// <inheritdoc/>
    public override MaintenancePlan? Plan(IMaintenanceCommand command) =>
        command is RebuildIndexesCommand indexes
            ? new MaintenancePlan(
                new MaintenanceStatement(
                    MsSqlMaintainedTables.Expression(indexes) + Query,
                    [
                        .. RequestedTables.Values(indexes.Tables),
                        new ScriptParameter("ReorganizePercent", indexes.ReorganizePercent),
                        new ScriptParameter("RebuildPercent", indexes.RebuildPercent),
                        new ScriptParameter("MinimumPages", indexes.MinimumPages),
                    ]),
                [])
            : null;

    // The most fragmented partition decides for the whole index. An index that does not allow page locks cannot be reorganized, so it is rebuilt.
    private const string Query = """

        SELECT CONCAT(w.[Path], N'.', w.[Name]) AS [Target],
               N'Rebuild' AS [Action],
               CAST(NULL AS nvarchar(max)) AS [Statement],
               CAST(N'does not exist' AS nvarchar(max)) AS [Problem]
        FROM Wanted AS w
        WHERE w.[object_id] IS NULL
        UNION ALL
        SELECT CONCAT(w.[Path], N'.', w.[Name], N'.', i.[name]),
               d.[Action],
               CONCAT(N'ALTER INDEX ', QUOTENAME(i.[name]), N' ON ', QUOTENAME(w.[Path]), N'.', QUOTENAME(w.[Name]), N' ', UPPER(d.[Action])),
               NULL
        FROM Wanted AS w
        JOIN sys.tables AS t ON t.[object_id] = w.[object_id] AND t.is_memory_optimized = 0
        JOIN sys.indexes AS i ON i.[object_id] = w.[object_id] AND i.[type] IN (1, 2) AND i.is_disabled = 0 AND i.is_hypothetical = 0
        CROSS APPLY (
            SELECT MAX(p.avg_fragmentation_in_percent) AS Fragmentation, SUM(p.page_count) AS Pages
            FROM sys.dm_db_index_physical_stats(DB_ID(), i.[object_id], i.index_id, NULL, N'LIMITED') AS p
            WHERE p.alloc_unit_type_desc = N'IN_ROW_DATA') AS f
        CROSS APPLY (
            SELECT CASE WHEN f.Fragmentation >= @RebuildPercent OR i.allow_page_locks = 0 THEN N'Rebuild' ELSE N'Reorganize' END AS [Action]) AS d
        WHERE f.Fragmentation >= @ReorganizePercent AND f.Pages >= @MinimumPages
        ORDER BY [Target];
        """;
}
