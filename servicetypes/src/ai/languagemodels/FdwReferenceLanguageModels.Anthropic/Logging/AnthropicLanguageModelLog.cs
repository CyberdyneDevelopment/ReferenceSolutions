using Fdw.MessageLogging;
using Fdw.Messages;
using Microsoft.Extensions.Logging;

namespace FdwReferenceLanguageModels.Anthropic.Logging;

/// <summary>
/// MessageLogging for the Anthropic provider: what only this provider can say. The failures every provider shares (rate limited, unavailable,
/// refused, a secret not found) are the coded messages of <c>LanguageModelLog</c> in FDW.
/// </summary>
/// <remarks>No message here carries the key, a request body or a reply.</remarks>
[MessageLoggingTypeCode("ANTHROPICLM")]
public static partial class AnthropicLanguageModelLog
{
    /// <summary>Logs that a client was opened for a call.</summary>
    /// <param name="logger">The logger that records the event.</param>
    /// <param name="modelName">The name of the model configuration.</param>
    /// <returns>The structured message for the event.</returns>
    [MessageLogging(EventId = 11000, Level = LogLevel.Trace,
        Message = "Opened an Anthropic client for language model '{modelName}'")]
    public static partial IGenericMessage ClientOpened(ILogger logger, string modelName);

    /// <summary>Logs that a request is sent.</summary>
    /// <param name="logger">The logger that records the event.</param>
    /// <param name="modelName">The name of the model configuration.</param>
    /// <param name="modelId">The model id the request is for.</param>
    /// <param name="streamed">Whether the reply is streamed.</param>
    /// <returns>The structured message for the event.</returns>
    [MessageLogging(EventId = 11001, Level = LogLevel.Debug,
        Message = "Sending a request for language model '{modelName}' (model id '{modelId}', streamed: {streamed})")]
    public static partial IGenericMessage RequestSent(ILogger logger, string modelName, string modelId, bool streamed);

    /// <summary>Logs that the key read from the secret manager is empty.</summary>
    /// <param name="logger">The logger that records the event.</param>
    /// <param name="modelName">The name of the model configuration.</param>
    /// <param name="secretName">The name the key is asked for by. A name, never the value.</param>
    /// <returns>The structured message for the event.</returns>
    [MessageLogging(EventId = 20000, Level = LogLevel.Error,
        Message = "Language model '{modelName}': the secret '{secretName}' is empty; a key is required and none is applied")]
    public static partial IGenericMessage ApiKeyEmpty(ILogger logger, string modelName, string secretName);

    /// <summary>Logs that a file part has a media type the provider does not carry.</summary>
    /// <param name="logger">The logger that records the event.</param>
    /// <param name="modelName">The name of the model configuration.</param>
    /// <param name="mediaType">The media type of the file.</param>
    /// <returns>The structured message for the event.</returns>
    [MessageLogging(EventId = 21000, Level = LogLevel.Error,
        Message = "Language model '{modelName}' carries files of media type application/pdf and text/plain, not '{mediaType}'; no call was made")]
    public static partial IGenericMessage FileMediaTypeNotCarried(ILogger logger, string modelName, string mediaType);

    /// <summary>Logs that an image part has a media type the provider does not carry.</summary>
    /// <param name="logger">The logger that records the event.</param>
    /// <param name="modelName">The name of the model configuration.</param>
    /// <param name="mediaType">The media type of the image.</param>
    /// <returns>The structured message for the event.</returns>
    [MessageLogging(EventId = 21001, Level = LogLevel.Error,
        Message = "Language model '{modelName}' carries images of media type image/jpeg, image/png, image/gif and image/webp, not '{mediaType}'; no call was made")]
    public static partial IGenericMessage ImageMediaTypeNotCarried(ILogger logger, string modelName, string mediaType);

    /// <summary>Logs that a tool's input schema is not a JSON object schema.</summary>
    /// <param name="logger">The logger that records the event.</param>
    /// <param name="modelName">The name of the model configuration.</param>
    /// <param name="toolName">The name of the tool.</param>
    /// <returns>The structured message for the event.</returns>
    [MessageLogging(EventId = 21002, Level = LogLevel.Error,
        Message = "Language model '{modelName}': the input schema of tool '{toolName}' is not a JSON object schema; no call was made")]
    public static partial IGenericMessage ToolInputSchemaInvalid(ILogger logger, string modelName, string toolName);

    /// <summary>Logs that the arguments of a tool call in the conversation are not a JSON object.</summary>
    /// <param name="logger">The logger that records the event.</param>
    /// <param name="modelName">The name of the model configuration.</param>
    /// <param name="toolName">The name of the tool the call is for.</param>
    /// <returns>The structured message for the event.</returns>
    [MessageLogging(EventId = 21003, Level = LogLevel.Error,
        Message = "Language model '{modelName}': the arguments of a call to tool '{toolName}' are not a JSON object; no call was made")]
    public static partial IGenericMessage ToolCallArgumentsInvalid(ILogger logger, string modelName, string toolName);

    /// <summary>Logs that the provider has no setting for a reasoning effort.</summary>
    /// <param name="logger">The logger that records the event.</param>
    /// <param name="modelName">The name of the model configuration.</param>
    /// <param name="effortName">The name of the reasoning effort.</param>
    /// <returns>The structured message for the event.</returns>
    [MessageLogging(EventId = 21004, Level = LogLevel.Error,
        Message = "Language model '{modelName}': the Anthropic provider has no setting for the '{effortName}' reasoning effort; no call was made")]
    public static partial IGenericMessage EffortNotMapped(ILogger logger, string modelName, string effortName);

    /// <summary>Logs that the provider cannot run a hosted tool of a kind.</summary>
    /// <param name="logger">The logger that records the event.</param>
    /// <param name="modelName">The name of the model configuration.</param>
    /// <param name="kindName">The name of the hosted tool kind.</param>
    /// <returns>The structured message for the event.</returns>
    [MessageLogging(EventId = 90005, Level = LogLevel.Error,
        Message = "Language model '{modelName}': the Anthropic provider has no hosted tool of kind '{kindName}'; no call was made")]
    public static partial IGenericMessage HostedToolNotMapped(ILogger logger, string modelName, string kindName);

    /// <summary>Logs that a reply holds a content block the provider did not ask for and does not carry.</summary>
    /// <param name="logger">The logger that records the event.</param>
    /// <param name="modelName">The name of the model configuration.</param>
    /// <param name="blockKind">The kind of block.</param>
    /// <returns>The structured message for the event.</returns>
    [MessageLogging(EventId = 90004, Level = LogLevel.Error,
        Message = "Language model '{modelName}': the reply holds a '{blockKind}' block, which this provider does not carry")]
    public static partial IGenericMessage ContentBlockNotCarried(ILogger logger, string modelName, string blockKind);

    /// <summary>Logs that a message part has a kind this provider has no mapping for.</summary>
    /// <param name="logger">The logger that records the event.</param>
    /// <param name="modelName">The name of the model configuration.</param>
    /// <param name="kindName">The name of the part kind.</param>
    /// <returns>The structured message for the event.</returns>
    [MessageLogging(EventId = 90006, Level = LogLevel.Error,
        Message = "Language model '{modelName}': the Anthropic provider has no mapping for message parts of kind '{kindName}'; no call was made")]
    public static partial IGenericMessage PartKindNotMapped(ILogger logger, string modelName, string kindName);

    /// <summary>Logs that a message role has no mapping in this provider.</summary>
    /// <param name="logger">The logger that records the event.</param>
    /// <param name="modelName">The name of the model configuration.</param>
    /// <param name="roleName">The name of the role.</param>
    /// <returns>The structured message for the event.</returns>
    [MessageLogging(EventId = 90007, Level = LogLevel.Error,
        Message = "Language model '{modelName}': the Anthropic provider has no mapping for messages from role '{roleName}'; no call was made")]
    public static partial IGenericMessage RoleNotMapped(ILogger logger, string modelName, string roleName);
}
