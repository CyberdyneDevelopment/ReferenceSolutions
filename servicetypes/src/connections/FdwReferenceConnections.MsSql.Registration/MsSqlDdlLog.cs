using System.Diagnostics.CodeAnalysis;
using Fdw.MessageLogging;
using Fdw.Messages;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.MsSql;

/// <summary>
/// MessageLogging for DDL run on a SQL Server connection (FDW-3617).
/// </summary>
[ExcludeFromCodeCoverage]
[MessageLoggingTypeCode("MSSQLDDL")]
public static partial class MsSqlDdlLog
{
    /// <summary>Logs that a column names a SQL type that is none of the SQL Server column types; none is assumed for it.</summary>
    [MessageLogging(EventId = 21001, Level = LogLevel.Warning,
        Message = "Column '{columnName}' names SQL type '{sqlType}', which is no SQL Server column type",
        ClientMessage = "Column '{columnName}' names SQL type '{sqlType}', which is no SQL Server column type")]
    public static partial IGenericMessage ColumnTypeUnknown(ILogger logger, string columnName, string sqlType);

    /// <summary>Logs that DDL was asked to run on a connection that is not a SQL Server connection.</summary>
    [MessageLogging(EventId = 91001, Level = LogLevel.Error,
        Message = "[MsSql] ExecuteDdl called with wrong connection type: expected MsSqlConnection")]
    public static partial IGenericMessage ConnectionTypeMismatch(ILogger logger);
}
