using Fdw.MessageLogging;
using Fdw.Messages;
using Microsoft.Extensions.Logging;

namespace FdwReferenceNotifications.Endpoints;

/// <summary>The coded messages the fdwreferencemessaging endpoints answer a refusal or a fault with: one per reason, each with the client text it shows (FDW-2335).</summary>
[MessageLoggingTypeCode("RSTMSGANSWERS")]
public static partial class FdwReferenceMessagingAnswerLog
{
    /// <summary>
    /// Warning: a create stated a description for a notification whose type keeps none (FDW-9831). The notification contract holds no description (FDW-9830), so a
    /// text the type cannot keep would be lost; it is refused instead. A validation refusal (category 2), so the caller is answered with a client error.
    /// </summary>
    [MessageLogging(EventId = 20001, Level = LogLevel.Warning,
        Message = "Cannot create notification '{notificationName}': its type '{implementationName}' keeps no description, and the request states one",
        ClientMessage = "A notification of type '{implementationName}' has no description; send none")]
    public static partial IGenericMessage NotificationTypeKeepsNoDescription(ILogger logger, string notificationName, string implementationName);
}
