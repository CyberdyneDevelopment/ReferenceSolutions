using Fdw.Collections.Attributes;
using Fdw.Commands.Data;
using Fdw.Commands.Data.Abstractions;
using Fdw.Services.Connections.Abstractions;

namespace FdwReferenceConnections.Script;

/// <summary>Rebuilds the indexes of a PostgreSQL database by how fragmented each one is (FDW-10372).</summary>
/// <remarks>
/// B-tree indexes only. PostgreSQL has no reorganize, so an index between the two percents is left as it is and listed as <c>LeftAsIs</c>.
/// The fragmentation comes from the <c>pgstattuple</c> extension, which the database must have.
/// </remarks>
[TypeOption(typeof(PostgreSqlMaintenanceTranslators), "RebuildIndexes")]
public sealed class PostgreSqlRebuildIndexesTranslator : MaintenanceTranslatorBase
{
    /// <summary>Initializes a new instance of the <see cref="PostgreSqlRebuildIndexesTranslator"/> class.</summary>
    public PostgreSqlRebuildIndexesTranslator() : base("RebuildIndexes")
    {
    }

    /// <inheritdoc/>
    public override MaintenancePlan? Plan(IMaintenanceCommand command) =>
        command is RebuildIndexesCommand indexes
            ? new MaintenancePlan(
                new MaintenanceStatement(
                    PostgreSqlMaintainedTables.Expression(indexes) + Query,
                    [
                        .. RequestedTables.Values(indexes.Tables),
                        new ScriptParameter("ReorganizePercent", indexes.ReorganizePercent),
                        new ScriptParameter("RebuildPercent", indexes.RebuildPercent),
                        new ScriptParameter("MinimumPages", indexes.MinimumPages),
                    ]),
                [])
            : null;

    private const string Query = """

        SELECT w.path || '.' || w.name AS "Target",
               'Rebuild' AS "Action",
               NULL::text AS "Statement",
               CASE WHEN w.oid IS NULL THEN 'does not exist' ELSE 'is partitioned: list its partitions' END AS "Problem"
        FROM wanted AS w
        WHERE w.oid IS NULL OR w.relkind = 'p'
        UNION ALL
        SELECT w.path || '.' || w.name || '.' || i.relname,
               CASE WHEN s.leaf_fragmentation >= @RebuildPercent THEN 'Rebuild' ELSE 'LeftAsIs' END,
               CASE WHEN s.leaf_fragmentation >= @RebuildPercent THEN format('REINDEX INDEX CONCURRENTLY %I.%I', w.path, i.relname) END,
               NULL::text
        FROM wanted AS w
        JOIN pg_index AS x ON x.indrelid = w.oid AND x.indisvalid
        JOIN pg_class AS i ON i.oid = x.indexrelid AND i.relkind = 'i'
        JOIN pg_am AS a ON a.oid = i.relam AND a.amname = 'btree'
        CROSS JOIN LATERAL pgstatindex(i.oid::regclass) AS s
        WHERE s.leaf_fragmentation <> 'NaN'::float8
          AND s.leaf_fragmentation >= @ReorganizePercent
          AND s.index_size / current_setting('block_size')::bigint >= @MinimumPages
        ORDER BY 1;
        """;
}
