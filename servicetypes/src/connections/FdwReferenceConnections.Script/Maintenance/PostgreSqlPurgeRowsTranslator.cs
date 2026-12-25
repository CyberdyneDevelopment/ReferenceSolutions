using Fdw.Collections.Attributes;
using Fdw.Commands.Data;
using Fdw.Commands.Data.Abstractions;
using Fdw.Services.Connections.Abstractions;

namespace FdwReferenceConnections.Script;

/// <summary>Deletes the old rows of a PostgreSQL table, at most a stated number of them (FDW-10372).</summary>
[TypeOption(typeof(PostgreSqlMaintenanceTranslators), "PurgeRows")]
public sealed class PostgreSqlPurgeRowsTranslator : MaintenanceTranslatorBase
{
    /// <summary>Initializes a new instance of the <see cref="PostgreSqlPurgeRowsTranslator"/> class.</summary>
    public PostgreSqlPurgeRowsTranslator() : base("PurgeRows")
    {
    }

    /// <inheritdoc/>
    public override MaintenancePlan? Plan(IMaintenanceCommand command) =>
        command is PurgeRowsCommand purge
            ? new MaintenancePlan(
                new MaintenanceStatement(
                    Query,
                    [
                        new ScriptParameter("Path", purge.Table.Path),
                        new ScriptParameter("Name", purge.Table.Name),
                        new ScriptParameter("DateColumn", purge.DateColumn),
                        new ScriptParameter("HasTimeZone", purge.ColumnTimeZone is not null),
                    ]),
                [new ScriptParameter("MostRows", purge.MostRows), new ScriptParameter("Before", purge.BeforeAsColumnDate())])
            : null;

    // A row is found by where it is stored. In a table with partitions that place is only unique together with the partition, and such a table is read
    // whole for each delete. The date is tested again on the row itself, so a row that was given a later date in the meantime stays.
    private const string Query = """
        SELECT @Path || '.' || @Name AS "Target",
               'Purge' AS "Action",
               format(
                   CASE WHEN c.relhassubclass
                       THEN 'DELETE FROM %1$I.%2$I WHERE (tableoid, ctid) IN (SELECT tableoid, ctid FROM %1$I.%2$I WHERE %3$I < @Before LIMIT @MostRows) AND %3$I < @Before'
                       ELSE 'DELETE FROM %1$I.%2$I WHERE ctid = ANY (ARRAY(SELECT ctid FROM %1$I.%2$I WHERE %3$I < @Before LIMIT @MostRows)) AND %3$I < @Before'
                   END, @Path, @Name, @DateColumn) AS "Statement",
               CASE
                   WHEN c.oid IS NULL THEN 'does not exist'
                   WHEN a.attnum IS NULL THEN 'has no column ' || @DateColumn
                   WHEN a.atttypid = 'timestamptz'::regtype AND @HasTimeZone
                       THEN 'has an offset in the dates of ' || @DateColumn || ', so it takes no time zone'
                   WHEN a.atttypid IN ('timestamp'::regtype, 'date'::regtype) AND NOT @HasTimeZone
                       THEN 'has no offset in the dates of ' || @DateColumn || ', so it requires the time zone they are in'
                   WHEN a.atttypid NOT IN ('timestamptz'::regtype, 'timestamp'::regtype, 'date'::regtype)
                       THEN 'has no dates in ' || @DateColumn
               END AS "Problem"
        FROM (VALUES (1)) AS one (one)
        LEFT JOIN pg_namespace AS n ON n.nspname = @Path
        LEFT JOIN pg_class AS c ON c.relnamespace = n.oid AND c.relname = @Name AND c.relkind IN ('r', 'p')
        LEFT JOIN pg_attribute AS a ON a.attrelid = c.oid AND a.attname = @DateColumn AND a.attnum > 0 AND NOT a.attisdropped;
        """;
}
