using Fdw.Collections.Attributes;
using Fdw.Commands.Data;
using Fdw.Commands.Data.Abstractions;
using Fdw.Services.Connections.Abstractions;

namespace FdwReferenceConnections.Script;

/// <summary>Refreshes the statistics of PostgreSQL tables (FDW-10372).</summary>
[TypeOption(typeof(PostgreSqlMaintenanceTranslators), "UpdateStatistics")]
public sealed class PostgreSqlUpdateStatisticsTranslator : MaintenanceTranslatorBase
{
    /// <summary>Initializes a new instance of the <see cref="PostgreSqlUpdateStatisticsTranslator"/> class.</summary>
    public PostgreSqlUpdateStatisticsTranslator() : base("UpdateStatistics")
    {
    }

    /// <inheritdoc/>
    public override MaintenancePlan? Plan(IMaintenanceCommand command) =>
        command is UpdateStatisticsCommand statistics
            ? new MaintenancePlan(
                new MaintenanceStatement(PostgreSqlMaintainedTables.Expression(statistics) + Query, [.. RequestedTables.Values(statistics.Tables)]),
                [])
            : null;

    private const string Query = """

        SELECT w.path || '.' || w.name AS "Target",
               'UpdateStatistics' AS "Action",
               format('ANALYZE %I.%I', w.path, w.name) AS "Statement",
               CASE WHEN w.oid IS NULL THEN 'does not exist' END AS "Problem"
        FROM wanted AS w
        ORDER BY 1;
        """;
}
