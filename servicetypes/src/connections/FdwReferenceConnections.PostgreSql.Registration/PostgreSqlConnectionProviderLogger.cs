using Fdw.Messages;
using Fdw.MessageLogging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.PostgreSql;

/// <summary>
/// MessageLogging for the PostgreSql implementation provider of the Connection domain (FDW-6360).
/// EventId range: 21103.
/// </summary>
[MessageLoggingTypeCode("FDW")]
public static partial class PostgreSqlConnectionProviderLogger
{
    /// <summary>Records that a connection whose authentication method reads values states none.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="connectionName">The connection being built.</param>
    /// <returns>The logged message.</returns>
    [MessageLogging(
        EventId = 21103,
        Level = LogLevel.Error,
        Message = "Connection '{connectionName}' states no AdditionalProperties, which hold the values its authentication method reads; state them")]
    public static partial IGenericMessage AdditionalPropertiesNotStated(
        ILogger<PostgreSqlConnectionProvider> logger,
        string connectionName);
}
