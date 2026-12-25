using Fdw.Collections.Attributes;
using Fdw.Commands.Data;
using Fdw.Commands.Data.Abstractions;
using Fdw.Services.Connections.Abstractions;

namespace FdwReferenceConnections.Script;

/// <summary>Starts a new SQL Server error log (FDW-10372).</summary>
/// <remarks>The server allows <c>sp_cycle_errorlog</c> to <c>sysadmin</c> only; any other login runs a signed procedure.</remarks>
[TypeOption(typeof(MsSqlMaintenanceTranslators), "CycleErrorLog")]
public sealed class MsSqlCycleErrorLogTranslator : MaintenanceTranslatorBase
{
    /// <summary>Initializes a new instance of the <see cref="MsSqlCycleErrorLogTranslator"/> class.</summary>
    public MsSqlCycleErrorLogTranslator() : base("CycleErrorLog")
    {
    }

    /// <inheritdoc/>
    public override MaintenancePlan? Plan(IMaintenanceCommand command) =>
        command is CycleErrorLogCommand cycle
            ? new MaintenancePlan(
                cycle.Procedure is { } procedure
                    ? new MaintenanceStatement(ProcedureQuery, [new ScriptParameter("Path", procedure.Path), new ScriptParameter("Name", procedure.Name)])
                    : new MaintenanceStatement(ServerQuery, []),
                [])
            : null;

    private const string ServerQuery = """
        SELECT CONVERT(nvarchar(256), SERVERPROPERTY(N'ServerName')) AS [Target],
               N'CycleErrorLog' AS [Action],
               N'EXEC sys.sp_cycle_errorlog' AS [Statement],
               CAST(NULL AS nvarchar(max)) AS [Problem];
        """;

    private const string ProcedureQuery = """
        SELECT CONCAT(@Path, N'.', @Name) AS [Target],
               N'CycleErrorLog' AS [Action],
               CONCAT(N'EXEC ', QUOTENAME(@Path), N'.', QUOTENAME(@Name)) AS [Statement],
               CASE WHEN OBJECT_ID(CONCAT(QUOTENAME(@Path), N'.', QUOTENAME(@Name)), N'P') IS NULL
                    THEN N'is not a procedure this login can see' END AS [Problem];
        """;
}
