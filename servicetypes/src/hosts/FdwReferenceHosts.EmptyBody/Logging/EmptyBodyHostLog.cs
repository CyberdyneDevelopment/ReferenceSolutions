using Fdw.MessageLogging;
using Fdw.Messages;
using Microsoft.Extensions.Logging;

namespace FdwReferenceHosts.EmptyBody.Logging;

/// <summary>Structured events for the CORS host option.</summary>
[MessageLoggingTypeCode("FDW")]
public static partial class EmptyBodyHostLog
{
    /// <summary>Logs that the configuration handed to the factory was not a CORS record.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="actualType">The type actually supplied.</param>
    /// <returns>The structured message for the event.</returns>
    [MessageLogging(EventId = 62001, Level = LogLevel.Error,
        Message = "The CORS host factory was given a '{actualType}', not a EmptyBodyHostConfiguration",
        TypeCode = new[] { 'E', 'M', 'P', 'T', 'Y', 'B', 'O', 'D', 'Y', 'H', 'O', 'S', 'T' })]
    public static partial IGenericMessage ConfigurationNotEmptyBody(ILogger logger, string actualType);

    /// <summary>Logs that a command was sent to a service that executes nothing.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="commandType">The command that was sent.</param>
    /// <returns>The structured message for the event.</returns>
    [MessageLogging(EventId = 62002, Level = LogLevel.Error,
        Message = "The CORS host service carries a policy and executes nothing; it was sent a '{commandType}'")]
    public static partial IGenericMessage ServiceExecutesNothing(ILogger logger, string commandType);
}
