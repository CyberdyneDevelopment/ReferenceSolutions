using Fdw.MessageLogging;
using Fdw.Messages;
using Microsoft.Extensions.Logging;

namespace FdwReferenceHosts.SqlServerEndpoint.Logging;

/// <summary>
/// Structured log messages for the SQL Server endpoint host option.
/// </summary>
[MessageLoggingTypeCode("FDW")]
public static partial class SqlServerEndpointHostLog
{
    /// <summary>The host service was sent a command.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="commandType">The command's type.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 62401, Level = LogLevel.Error,
        Message = "The SQL Server endpoint host service carries settings and executes nothing; it was sent a '{commandType}'")]
    public static partial IGenericMessage ServiceExecutesNothing(ILogger logger, string commandType);

    /// <summary>The endpoint's row is missing or is not a host row.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="name">The row's name.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 62402, Level = LogLevel.Error,
        Message = "No SqlServerEndpoint row named '{name}' with a host implementation is configured; where and as what this host listens for SQL Server clients is configuration, not a default")]
    public static partial IGenericMessage RowMissing(ILogger logger, string name);

    /// <summary>A setting on the endpoint's row cannot be used.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="setting">The setting.</param>
    /// <param name="reason">Why it cannot be used.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 62403, Level = LogLevel.Error,
        Message = "The SQL Server endpoint setting {setting} cannot be used: {reason}")]
    public static partial IGenericMessage SettingInvalid(ILogger logger, string setting, string reason);

    /// <summary>A secret the endpoint names cannot be read.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="secretName">The secret's name.</param>
    /// <param name="secretManagerName">The secret manager it was read from.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 62404, Level = LogLevel.Error,
        Message = "The SQL Server endpoint secret '{secretName}' cannot be read from secret manager '{secretManagerName}'")]
    public static partial IGenericMessage SecretUnreadable(ILogger logger, string secretName, string secretManagerName);

    /// <summary>The endpoint's options were read.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="endpoint">The address and port listened on.</param>
    /// <param name="serverName">The server name presented.</param>
    /// <param name="loginFlowName">The flow a SQL login runs.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 62405, Level = LogLevel.Information,
        Message = "The SQL Server endpoint will listen on {endpoint} as '{serverName}', signing logins in through flow '{loginFlowName}'")]
    public static partial IGenericMessage OptionsRead(ILogger logger, string endpoint, string serverName, string loginFlowName);

    /// <summary>The row names no source for its port.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="endpoint">The row's name.</param>
    /// <param name="known">The sources a row may name.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 62406, Level = LogLevel.Error,
        Message = "The SQL Server endpoint row '{endpoint}' does not state PortSource; where its port comes from is configuration, not a default. Name one of: {known}")]
    public static partial IGenericMessage PortSourceNotStated(ILogger logger, string endpoint, string known);

    /// <summary>The row names a port source no option answers to.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="endpoint">The row's name.</param>
    /// <param name="source">The source the row names.</param>
    /// <param name="known">The sources a row may name.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 62407, Level = LogLevel.Error,
        Message = "The SQL Server endpoint row '{endpoint}' names PortSource '{source}', which is not a port source. Name one of: {known}")]
    public static partial IGenericMessage PortSourceUnknown(ILogger logger, string endpoint, string source, string known);

    /// <summary>The row takes its port from the slot file and the host declares no slot file.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="endpoint">The row's name.</param>
    /// <param name="variable">The environment variable that names the slot file.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 62408, Level = LogLevel.Error,
        Message = "The SQL Server endpoint row '{endpoint}' takes its port from the slot file, and {variable} is not set; no port is assumed")]
    public static partial IGenericMessage SlotFileNotDeclared(ILogger logger, string endpoint, string variable);

    /// <summary>The slot file states no port for the endpoint.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="endpoint">The row's name.</param>
    /// <param name="file">The slot file.</param>
    /// <param name="key">The key the port is read from.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 62409, Level = LogLevel.Error,
        Message = "The SQL Server endpoint row '{endpoint}' takes its port from the slot file '{file}', which states no {key}; no port is assumed")]
    public static partial IGenericMessage SlotFilePortNotStated(ILogger logger, string endpoint, string file, string key);

    /// <summary>The slot file's port for the endpoint is not a TCP port.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="endpoint">The row's name.</param>
    /// <param name="file">The slot file.</param>
    /// <param name="key">The key the port is read from.</param>
    /// <param name="stated">What the file states.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 62410, Level = LogLevel.Error,
        Message = "The SQL Server endpoint row '{endpoint}' takes its port from the slot file '{file}', whose {key} is '{stated}', not a TCP port")]
    public static partial IGenericMessage SlotFilePortInvalid(ILogger logger, string endpoint, string file, string key, string stated);

    /// <summary>The row takes its port from the slot file and also states a Port.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="endpoint">The row's name.</param>
    /// <param name="port">The Port the row states.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 62411, Level = LogLevel.Error,
        Message = "The SQL Server endpoint row '{endpoint}' takes its port from the slot file and also states Port {port}; a value nothing reads is a second source, so state one")]
    public static partial IGenericMessage PortAlsoStated(ILogger logger, string endpoint, int port);

    /// <summary>The row takes its own port and it is not a TCP port.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="endpoint">The row's name.</param>
    /// <param name="port">The Port the row states.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 62412, Level = LogLevel.Error,
        Message = "The SQL Server endpoint row '{endpoint}' takes its own port, and Port {port} is not a TCP port; no port is assumed")]
    public static partial IGenericMessage OwnPortInvalid(ILogger logger, string endpoint, int port);
}
