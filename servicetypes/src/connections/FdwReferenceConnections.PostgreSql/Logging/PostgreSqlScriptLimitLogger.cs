using Fdw.MessageLogging;
using Fdw.Messages;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.PostgreSql.Logging;

/// <summary>MessageLogging for scripts refused because of the rights of their login (FDW-10829).</summary>
[MessageLoggingTypeCode("PGSQL")]
public static partial class PostgreSqlScriptLimitLogger
{
    /// <summary>The login is a superuser, can become one, or can use the files and programs of the server.</summary>
    [MessageLogging(EventId = 100830, Level = LogLevel.Error,
        Message = "Connection '{connectionName}' takes no scripts: its login is or can become a superuser, or a member of pg_execute_server_program, pg_read_server_files or pg_write_server_files, so a script would not stay inside the connection's database. Give the connection a login without those rights",
        ClientMessage = "Connection '{connectionName}' takes no scripts: its login has rights on the whole server, so a script would not stay inside the connection's database. Give the connection a login without those rights")]
    public static partial IGenericMessage ServerRightsRefused(ILogger logger, string connectionName);
}
