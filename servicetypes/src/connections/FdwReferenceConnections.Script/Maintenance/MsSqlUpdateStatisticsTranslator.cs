using Fdw.Collections.Attributes;
using Fdw.Commands.Data;
using Fdw.Commands.Data.Abstractions;
using Fdw.Services.Connections.Abstractions;

namespace FdwReferenceConnections.Script;

/// <summary>Refreshes the statistics of SQL Server tables (FDW-10372).</summary>
[TypeOption(typeof(MsSqlMaintenanceTranslators), "UpdateStatistics")]
public sealed class MsSqlUpdateStatisticsTranslator : MaintenanceTranslatorBase
{
    /// <summary>Initializes a new instance of the <see cref="MsSqlUpdateStatisticsTranslator"/> class.</summary>
    public MsSqlUpdateStatisticsTranslator() : base("UpdateStatistics")
    {
    }

    /// <inheritdoc/>
    public override MaintenancePlan? Plan(IMaintenanceCommand command) =>
        command is UpdateStatisticsCommand statistics
            ? new MaintenancePlan(
                new MaintenanceStatement(MsSqlMaintainedTables.Expression(statistics) + Query, [.. RequestedTables.Values(statistics.Tables)]),
                [])
            : null;

    private const string Query = """

        SELECT CONCAT(w.[Path], N'.', w.[Name]) AS [Target],
               N'UpdateStatistics' AS [Action],
               CONCAT(N'UPDATE STATISTICS ', QUOTENAME(w.[Path]), N'.', QUOTENAME(w.[Name])) AS [Statement],
               CASE WHEN w.[object_id] IS NULL THEN N'does not exist' END AS [Problem]
        FROM Wanted AS w
        ORDER BY [Target];
        """;
}
