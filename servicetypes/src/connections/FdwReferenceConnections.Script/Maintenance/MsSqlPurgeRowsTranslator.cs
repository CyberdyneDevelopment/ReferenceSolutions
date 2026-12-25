using Fdw.Collections.Attributes;
using Fdw.Commands.Data;
using Fdw.Commands.Data.Abstractions;
using Fdw.Services.Connections.Abstractions;

namespace FdwReferenceConnections.Script;

/// <summary>Deletes the old rows of a SQL Server table, at most a stated number of them (FDW-10372).</summary>
[TypeOption(typeof(MsSqlMaintenanceTranslators), "PurgeRows")]
public sealed class MsSqlPurgeRowsTranslator : MaintenanceTranslatorBase
{
    /// <summary>Initializes a new instance of the <see cref="MsSqlPurgeRowsTranslator"/> class.</summary>
    public MsSqlPurgeRowsTranslator() : base("PurgeRows")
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

    private const string Query = """
        SELECT CONCAT(@Path, N'.', @Name) AS [Target],
               N'Purge' AS [Action],
               CONCAT(N'DELETE TOP (@MostRows) FROM ', QUOTENAME(@Path), N'.', QUOTENAME(@Name), N' WHERE ', QUOTENAME(@DateColumn), N' < @Before') AS [Statement],
               CASE
                   WHEN t.[object_id] IS NULL THEN N'does not exist'
                   WHEN c.column_id IS NULL THEN CONCAT(N'has no column ', @DateColumn)
                   WHEN y.[Type] = N'datetimeoffset' AND @HasTimeZone = 1
                       THEN CONCAT(N'has an offset in the dates of ', @DateColumn, N', so it takes no time zone')
                   WHEN y.[Type] IN (N'date', N'datetime', N'datetime2', N'smalldatetime') AND @HasTimeZone = 0
                       THEN CONCAT(N'has no offset in the dates of ', @DateColumn, N', so it requires the time zone they are in')
                   WHEN y.[Type] NOT IN (N'datetimeoffset', N'date', N'datetime', N'datetime2', N'smalldatetime')
                       THEN CONCAT(N'has no dates in ', @DateColumn)
               END AS [Problem]
        FROM (VALUES (1)) AS one (one)
        LEFT JOIN sys.tables AS t ON t.[object_id] = OBJECT_ID(CONCAT(QUOTENAME(@Path), N'.', QUOTENAME(@Name)), N'U')
        LEFT JOIN sys.columns AS c ON c.[object_id] = t.[object_id] AND c.[name] = @DateColumn
        OUTER APPLY (SELECT TYPE_NAME(c.system_type_id) AS [Type]) AS y;
        """;
}
