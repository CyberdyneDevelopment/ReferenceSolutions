using Fdw.Collections.Attributes;
using Fdw.Commands.Data;
using Fdw.Commands.Data.Abstractions;
using Fdw.Services.Connections.Abstractions;

namespace FdwReferenceConnections.Script;

/// <summary>Backs up the transaction log of the connection's SQL Server database (FDW-10372).</summary>
/// <remarks>A backup is added to the file when it exists.</remarks>
[TypeOption(typeof(MsSqlMaintenanceTranslators), "BackUpLog")]
public sealed class MsSqlBackUpLogTranslator : MaintenanceTranslatorBase
{
    /// <summary>Initializes a new instance of the <see cref="MsSqlBackUpLogTranslator"/> class.</summary>
    public MsSqlBackUpLogTranslator() : base("BackUpLog")
    {
    }

    /// <inheritdoc/>
    public override MaintenancePlan? Plan(IMaintenanceCommand command) =>
        command is BackUpLogCommand backup
            ? new MaintenancePlan(new MaintenanceStatement(Query, []), [new ScriptParameter("Destination", backup.Destination)])
            : null;

    private const string Query = """
        SELECT d.[name] AS [Target],
               N'BackUpLog' AS [Action],
               CONCAT(N'BACKUP LOG ', QUOTENAME(d.[name]), N' TO DISK = @Destination') AS [Statement],
               CASE WHEN d.recovery_model = 3 THEN N'is in the simple recovery model, which keeps no log to back up' END AS [Problem]
        FROM sys.databases AS d
        WHERE d.database_id = DB_ID();
        """;
}
